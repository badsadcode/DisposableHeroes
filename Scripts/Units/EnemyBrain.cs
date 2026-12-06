using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;

namespace DisposableHeroes.Units;

/// <summary>
/// A junta soldier's decision-making.
///   Patrol      walk between patrol points (or stand guard), looking ahead within a field of view.
///   Investigate heard distant gunfire or got shot by someone unseen: go and look.
///   Combat      found a squad soldier:
///                 · runs for cover that protects from the target, then fights from it
///                 · one soldier per group may flank instead, swinging wide to hit you from the side
///                 · fires in bursts; keeps its head down when pinned by suppressing fire
///                 · lost sight? sprays where you were for a moment, then hunts your last known position
/// </summary>
public partial class EnemyBrain : Node
{
    private enum State { Patrol, Investigate, Combat }

    [Export] public float PatrolFieldOfView { get; set; } = 130f;
    [Export] public float PreferredRange { get; set; } = 14f;
    [Export] public float ReactionTime { get; set; } = 0.6f;
    [Export] public float AccuracyPenalty { get; set; } = 1.4f;
    [Export] public float PatrolSpeed { get; set; } = 0.4f;

    private const float ScanInterval = 0.2f;
    private const float GiveUpAfter = 5f;
    private const float SuppressiveFireWindow = 1.8f;
    private const float LookAroundTime = 2.5f;
    private const float CoverSearchRadius = 14f;
    private const float GiveUpWhileHiding = 10f;    // sheltering behind a tall wall: wait longer before going to look
    private const float InvestigateArriveDistance = 6f;
    private const float FlankAllyRadius = 20f;
    private const float FlankTimeout = 10f;

    /// <summary>Enemies currently flanking: at most one per fight.</summary>
    private static readonly HashSet<EnemyBrain> Flankers = new();
    private static readonly HashSet<EnemyBrain> AllBrains = new();

    public Unit Unit { get; private set; } = null!;
    public bool InCombat => _state == State.Combat;

    private State _state = State.Patrol;
    private readonly List<Vector3> _patrol = new();
    private int _patrolIndex;
    private float _waitTimer;
    private Vector3 _home;

    private Unit? _target;
    private Vector3 _lastKnown;
    private float _lostSightTimer;
    private float _reactionTimer;
    private int _burstLeft;
    private float _burstPause;
    private float _scanTimer;
    private float _repositionTimer;
    private float _lookAroundTimer;
    private bool _flanking;
    private float _flankTimer;
    private Vector3 _flankGoal;
    private bool _hiding;        // in cover that hides us but we can't shoot from
    private Vector3? _compromisedFrom; // got shot here from this position: next reposition hides from THAT
    private bool _peeking;       // leaning out from hiding cover to fire a burst
    private float _peekTimer, _peekCooldown;
    private CoverPoint? _peekHome;
    private bool _legIsHop;      // the current investigate leg ends at a cover point: pause there
    private float _hopPause;

    public override void _Ready()
    {
        Unit = GetParent<Unit>();
        // Children are ready before their parent: wait for the Unit to wire up its components.
        Unit.Ready += OnUnitReady;
    }

    private void OnUnitReady()
    {
        Unit.Weapon.SpreadMultiplier = AccuracyPenalty;
        Unit.Health.Damaged += OnDamaged;
        Unit.Health.Died += _ => StopFlanking();
        EventBus.Instance.ShotFired += OnShotHeard;
        EventBus.Instance.Explosion += OnExplosionHeard;
        _scanTimer = (float)GD.RandRange(0.0, ScanInterval);
        _home = Unit.GlobalPosition;
        AllBrains.Add(this);
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance != null)
        {
            EventBus.Instance.ShotFired -= OnShotHeard;
            EventBus.Instance.Explosion -= OnExplosionHeard;
        }
        Flankers.Remove(this);
        AllBrains.Remove(this);
    }

    public void SetPatrol(IEnumerable<Vector3> points)
    {
        _patrol.Clear();
        _patrol.AddRange(points);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Unit.IsAlive) return;
        float dt = (float)delta;

        _scanTimer -= dt;
        if (_scanTimer <= 0f)
        {
            _scanTimer = ScanInterval;
            if (_state != State.Combat)
            {
                float fov = _state == State.Patrol ? PatrolFieldOfView : 220f;
                if (Perception.FindNearestDetectableHostile(Unit, Perception.SightRange, fov) is Unit spotted)
                    EnterCombat(spotted);
            }
        }

        switch (_state)
        {
            case State.Patrol: UpdatePatrol(dt); break;
            case State.Investigate: UpdateInvestigate(dt); break;
            case State.Combat: UpdateCombat(dt); break;
        }
    }

    // ---- Patrol ----

    private void UpdatePatrol(float dt)
    {
        Unit.SpeedMultiplier = PatrolSpeed;
        Unit.LookTarget = null;
        if (Unit.HasDestination) return;

        if (_waitTimer > 0f)
        {
            _waitTimer -= dt;
            return;
        }

        _waitTimer = (float)GD.RandRange(1.5, 3.5);
        if (_patrol.Count == 0)
        {
            // Sentry: turn to look somewhere new.
            float a = (float)GD.RandRange(0.0, Mathf.Tau);
            Unit.LookTarget = Unit.GlobalPosition + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 5f;
            return;
        }

        // Walk home → p0 → p1 → ... → home.
        _patrolIndex = (_patrolIndex + 1) % (_patrol.Count + 1);
        Unit.MoveTo(_patrolIndex == 0 ? _home : _patrol[_patrolIndex - 1]);
    }

    // ---- Investigate ----

    /// <summary>
    /// Go and look at <paramref name="point"/>, carefully: cover to cover where cover exists, open ground only
    /// where it doesn't. <paramref name="duckFirst"/>: just got shot by someone unseen, get behind something
    /// first. (Before: a straight walk toward the gunfire, i.e. into it.)
    /// </summary>
    private void BeginInvestigate(Vector3 point, bool duckFirst = false)
    {
        StopFlanking();
        _state = State.Investigate;
        _target = null;
        _hiding = false;
        _lastKnown = point;
        _lookAroundTimer = LookAroundTime;
        _hopPause = 0f;

        if (duckFirst && CoverSystem.Current?.FindCover(Unit, Unit.GlobalPosition, point, 8f, 0f, 1000f) is CoverPoint shelter)
        {
            GoTo(shelter);
            _legIsHop = true;
            return;
        }
        NextInvestigateLeg();
    }

    private void NextInvestigateLeg()
    {
        if (CoverSystem.Current?.FindHop(Unit, _lastKnown) is CoverPoint hop)
        {
            GoTo(hop);
            _legIsHop = true;
        }
        else
        {
            Unit.MoveTo(_lastKnown);
            _legIsHop = false;
        }
    }

    private void UpdateInvestigate(float dt)
    {
        Unit.SpeedMultiplier = 0.85f;
        Unit.LookTarget = null;
        if (Unit.HasDestination) return;

        // Reached a bound: crouch there a moment, watching ahead, before the next one.
        if (_legIsHop)
        {
            _legIsHop = false;
            _hopPause = (float)GD.RandRange(0.6, 1.4);
        }
        if (_hopPause > 0f)
        {
            _hopPause -= dt;
            Unit.LookTarget = _lastKnown + Vector3.Up;
            return;
        }
        Vector3 toGoal = _lastKnown - Unit.GlobalPosition;
        toGoal.Y = 0f;
        if (toGoal.Length() > InvestigateArriveDistance)
        {
            NextInvestigateLeg();
            return;
        }

        _lookAroundTimer -= dt;
        if (_lookAroundTimer <= 0f)
        {
            _state = State.Patrol;
            _waitTimer = 0f;
            _patrolIndex = _patrol.Count; // next step heads home
        }
    }

    // ---- Combat ----

    private void EnterCombat(Unit target)
    {
        bool fresh = _state != State.Combat;
        _state = State.Combat;
        _target = target;
        _lastKnown = target.GlobalPosition;
        _lostSightTimer = 0f;
        _legIsHop = false;
        _peeking = false;

        if (!fresh) return;
        _reactionTimer = ReactionTime * (float)GD.RandRange(0.8, 1.4);
        _burstLeft = 0;
        _burstPause = 0f;
        _repositionTimer = 0f;
        if (!TryStartFlank()) ChoosePosition();
    }

    private void UpdateCombat(float dt)
    {
        if (_target == null || !IsInstanceValid(_target) || !_target.IsAlive)
        {
            if (Perception.FindNearestDetectableHostile(Unit, Perception.SightRange) is Unit next) EnterCombat(next);
            else BeginInvestigate(_lastKnown);
            return;
        }

        bool detected = Perception.CanDetect(Unit, _target, Perception.SightRange);
        if (detected)
        {
            _lastKnown = _target.GlobalPosition;
            _lostSightTimer = 0f;
        }
        else
        {
            _lostSightTimer += dt;
            if (_lostSightTimer > (_hiding ? GiveUpWhileHiding : GiveUpAfter))
            {
                BeginInvestigate(_lastKnown);
                return;
            }
        }

        // Where to stand.
        if (_flanking) UpdateFlank(dt);
        else if (_peeking) UpdatePeek(dt);
        else
        {
            _repositionTimer -= dt;
            if (_repositionTimer <= 0f) ChoosePosition();
            else if (_hiding && !Unit.HasDestination) MaybePeek(dt);
        }

        Vector3 aim = detected ? _target.CenterMass : _lastKnown + Vector3.Up;
        Unit.LookTarget = aim;
        Unit.SpeedMultiplier = Unit.HasDestination ? 1f : 0.8f; // sprint to cover

        if (_reactionTimer > 0f)
        {
            _reactionTimer -= dt;
            return;
        }

        // Pinned in cover: heads down, no shooting.
        if (Unit.IsPinned && Unit.CurrentCover != null) return;

        // Shoot what we see, or hose down the bushes where it just was.
        if (detected || _lostSightTimer < SuppressiveFireWindow)
            FireInBursts(dt, aim);
    }

    /// <summary>
    /// Where to fight from, judged against where the target was last SEEN (no peeking at its real position):
    ///   1. stay put if this is still a firing position (hidden at the hips, can shoot from the eyes)
    ///   2. otherwise run to the nearest firing position
    ///   3. none? at least get behind something (hiding beats bleeding)
    ///   4. nowhere to hide: hold ground, or back off if too close. Never charge across open ground.
    /// (Baseline before this: only 1-7% of the shots that reached enemies found them in cover.)
    /// </summary>
    private void ChoosePosition()
    {
        _repositionTimer = (float)GD.RandRange(1.5, 2.5);
        var cover = CoverSystem.Current;
        Vector3 threat = _compromisedFrom ?? _lastKnown;
        _compromisedFrom = null;
        Vector3 threatChest = threat + Vector3.Up;
        float maxRange = Unit.Weapon.Data.Range - 4f;

        if (cover == null) return;

        if (Unit.CurrentCover is CoverPoint here && here.Position.DistanceTo(threat) < maxRange
            && cover.IsFiringPosition(here, threatChest))
        {
            _hiding = false;
            return;
        }

        if (cover.FindFiringPosition(Unit, Unit.GlobalPosition, threatChest, CoverSearchRadius, 5f, maxRange) is CoverPoint firing)
        {
            GoTo(firing);
            _hiding = false;
            return;
        }

        if (Unit.CurrentCover is CoverPoint shelter && CoverSystem.Protects(shelter, threat) && cover.Shelters(shelter, threatChest))
        {
            _hiding = true;
            return;
        }

        if (cover.FindCover(Unit, Unit.GlobalPosition, threat, CoverSearchRadius, 4f, maxRange + 10f) is CoverPoint hide)
        {
            GoTo(hide);
            _hiding = true;
            return;
        }

        // Caught in the open with nothing nearby: hold and shoot, or give ground if they're right on top of us.
        _hiding = false;
        Vector3 away = Unit.GlobalPosition - threat;
        away.Y = 0f;
        if (away.Length() < 7f && away.LengthSquared() > 0.01f)
            Unit.MoveTo(NavigationServer3D.MapGetClosestPoint(Unit.Agent.GetNavigationMap(), Unit.GlobalPosition + away.Normalized() * 5f));
        else if (Unit.HasDestination)
            Unit.Stop();
    }

    // ---- Peeking: lean out from behind tall cover, fire a burst, duck back ----

    private const float PeekEvery = 2.2f;

    private void MaybePeek(float dt)
    {
        _peekCooldown -= dt;
        if (_peekCooldown > 0f || Unit.IsPinned || Unit.CurrentCover is not CoverPoint home) return;
        _peekCooldown = PeekEvery * (float)GD.RandRange(0.7, 1.4);

        Vector3? spot = FindPeekSpot(home, _lastKnown + Vector3.Up);
        if (spot == null) return;
        _peeking = true;
        _peekHome = home;
        _peekTimer = (float)GD.RandRange(1.6, 2.6);
        Unit.MoveTo(spot.Value);
    }

    private void UpdatePeek(float dt)
    {
        _peekTimer -= dt;
        if (_peekTimer > 0f && !Unit.IsPinned) return;
        // Duck back (sooner if pinned).
        _peeking = false;
        _peekCooldown = PeekEvery * (float)GD.RandRange(0.7, 1.4);
        if (_peekHome != null) Unit.MoveTo(_peekHome.Position);
    }

    /// <summary>A spot a step or two beside the cover, on the same side of it, with a clear eye-line to the threat.</summary>
    private Vector3? FindPeekSpot(CoverPoint home, Vector3 threatChest)
    {
        var space = Unit.GetWorld3D().DirectSpaceState;
        Rid map = Unit.Agent.GetNavigationMap();
        Vector3? best = null;
        float bestDist = float.MaxValue;
        foreach (float r in new[] { 1.2f, 2.0f })
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8f;
            Vector3 want = home.Position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            Vector3 cand = NavigationServer3D.MapGetClosestPoint(map, want);
            if (new Vector2(cand.X - want.X, cand.Z - want.Z).Length() > 0.3f) continue;
            cand.Y = home.Position.Y;
            if (!World.NavigationUtil.SameSide(space, home.Position, cand)) continue;
            var eye = PhysicsRayQueryParameters3D.Create(cand + Vector3.Up * 1.45f, threatChest, PhysicsLayers.SolidSightBlockers);
            if (space.IntersectRay(eye).Count > 0) continue;
            if (r < bestDist) { bestDist = r; best = cand; }
        }
        return best;
    }

    private void GoTo(CoverPoint p)
    {
        p.Occupant = Unit;
        if (!Unit.HasDestination || Unit.Destination.DistanceTo(p.Position) > 0.3f)
            Unit.MoveTo(p.Position);
    }

    private void FireInBursts(float dt, Vector3 aim)
    {
        if (_burstPause > 0f)
        {
            _burstPause -= dt;
            return;
        }
        if (_burstLeft <= 0) _burstLeft = (int)GD.RandRange(3, 6);

        if (!Unit.IsFacing(aim, 15f)) return;
        if (Unit.GlobalPosition.DistanceTo(aim) > Unit.Weapon.Data.Range) return;
        if (!Perception.HasClearLineOfFire(Unit, aim)) return;

        if (Unit.Weapon.TryFire(aim) && --_burstLeft <= 0)
            _burstPause = (float)GD.RandRange(0.6, 1.3) * (1f + Unit.Suppression);
    }

    // ---- Flanking ----

    /// <summary>If comrades are already fighting nearby and nobody is flanking yet, swing wide.</summary>
    private bool TryStartFlank()
    {
        Vector3 me = Unit.GlobalPosition;
        int alliesFighting = 0;
        Vector3 allySum = Vector3.Zero;
        foreach (var other in AllBrains)
        {
            if (other == this || !other.Unit.IsAlive || other.Unit.GlobalPosition.DistanceTo(me) > FlankAllyRadius) continue;
            if (Flankers.Contains(other)) return false; // someone's already doing it
            if (!other.InCombat) continue;
            alliesFighting++;
            allySum += other.Unit.GlobalPosition;
        }
        if (alliesFighting == 0 || GD.Randf() > 0.7f) return false;

        Vector3 target = _target!.GlobalPosition;
        Vector3 toMe = me - target;
        toMe.Y = 0f;
        toMe = toMe.LengthSquared() > 0.01f ? toMe.Normalized() : Vector3.Forward;
        Vector3 side = new(-toMe.Z, 0f, toMe.X);
        // Flank on the side away from where the rest of the group is.
        Vector3 allies = allySum / alliesFighting - target;
        if (side.Dot(allies) > 0f) side = -side;

        Vector3 flankPoint = target + toMe * 8f + side * 12f;
        flankPoint = NavigationServer3D.MapGetClosestPoint(Unit.Agent.GetNavigationMap(), flankPoint);

        Flankers.Add(this);
        CombatStats.FlanksStarted++;
        _flanking = true;
        _flankTimer = FlankTimeout;
        _flankGoal = flankPoint;
        NextFlankLeg();
        return true;
    }

    /// <summary>
    /// Bound toward the flank point cover to cover, sheltered from the target, crossing open ground only where
    /// there's no cover. (Measured: flankers sprinting in the open took up to 30 hits a fight.)
    /// </summary>
    private void NextFlankLeg()
    {
        if (CoverSystem.Current?.FindHop(Unit, _flankGoal, 10f, _lastKnown) is CoverPoint hop) GoTo(hop);
        else Unit.MoveTo(_flankGoal);
    }

    private void UpdateFlank(float dt)
    {
        _flankTimer -= dt;
        bool atGoal = Unit.GlobalPosition.DistanceTo(_flankGoal) < 3f;
        bool tooClose = Unit.GlobalPosition.DistanceTo(_lastKnown) < 8f;
        if (atGoal || tooClose || _flankTimer <= 0f)
        {
            StopFlanking();
            ChoosePosition();
            return;
        }
        if (!Unit.HasDestination) NextFlankLeg(); // reached a bound: next one
    }

    private void StopFlanking()
    {
        _flanking = false;
        Flankers.Remove(this);
    }

    // ---- Stimuli ----

    private void OnShotHeard(ShotEvent shot)
    {
        if (!Unit.IsAlive || _state == State.Combat) return;
        float dist = Unit.GlobalPosition.DistanceTo(shot.Position);
        if (dist > shot.NoiseRadius) return;

        if (shot.Faction != Unit.Faction)
        {
            // Close enough to pinpoint the shooter (and nothing solid in between)? Then it's a fight.
            if (dist < Perception.HearingRange && IsInstanceValid(shot.Shooter) && shot.Shooter.IsAlive
                && Perception.IsLineClear(Unit, Unit.EyePosition, shot.Shooter.CenterMass, ignoreFoliage: true))
            {
                EnterCombat(shot.Shooter);
                return;
            }
        }
        else if (dist > 15f)
        {
            return; // comrades shooting far away: not our business yet
        }

        // Already heading that way: don't re-path on every shot of a burst.
        if (_state == State.Investigate && _lastKnown.DistanceTo(shot.Position) < 8f) return;
        Vector3 jitter = new((float)GD.RandRange(-3.0, 3.0), 0f, (float)GD.RandRange(-3.0, 3.0));
        BeginInvestigate(shot.Position + jitter);
    }

    /// <summary>Everyone within earshot of a blast comes to see what happened.</summary>
    private void OnExplosionHeard(Vector3 position, float radius)
    {
        if (!Unit.IsAlive || _state == State.Combat) return;
        if (Unit.GlobalPosition.DistanceTo(position) > 40f) return;
        BeginInvestigate(position + new Vector3((float)GD.RandRange(-4.0, 4.0), 0f, (float)GD.RandRange(-4.0, 4.0)));
    }

    private void OnDamaged(DamageInfo info)
    {
        if (!Unit.IsAlive || info.Source is not Unit attacker || attacker.Faction == Unit.Faction) return;
        bool wasInCombat = _state == State.Combat;
        if (Perception.CanDetect(Unit, attacker, Perception.SightRange)) EnterCombat(attacker);
        else if (!wasInCombat) BeginInvestigate(attacker.GlobalPosition, duckFirst: true);

        // Hit while fighting: wherever we are isn't safe from THIS shooter. Re-think position now.
        if (wasInCombat && !_flanking)
        {
            _compromisedFrom = attacker.GlobalPosition;
            _peeking = false;
            _repositionTimer = 0f;
        }
    }
}
