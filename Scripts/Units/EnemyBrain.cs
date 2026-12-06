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
    private const float CoverSearchRadius = 11f;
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
        _scanTimer = (float)GD.RandRange(0.0, ScanInterval);
        _home = Unit.GlobalPosition;
        AllBrains.Add(this);
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance != null) EventBus.Instance.ShotFired -= OnShotHeard;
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

    private void BeginInvestigate(Vector3 point)
    {
        StopFlanking();
        _state = State.Investigate;
        _target = null;
        _lastKnown = point;
        _lookAroundTimer = LookAroundTime;
        Unit.MoveTo(point);
    }

    private void UpdateInvestigate(float dt)
    {
        Unit.SpeedMultiplier = 0.85f;
        Unit.LookTarget = null;
        if (Unit.HasDestination) return;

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
            if (_lostSightTimer > GiveUpAfter)
            {
                BeginInvestigate(_lastKnown);
                return;
            }
        }

        // Where to stand.
        if (_flanking) UpdateFlank(dt);
        else
        {
            _repositionTimer -= dt;
            if (_repositionTimer <= 0f) ChoosePosition();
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

    /// <summary>Stay in good cover; otherwise run for the nearest cover that protects from the target.</summary>
    private void ChoosePosition()
    {
        _repositionTimer = (float)GD.RandRange(1.5, 2.5);
        Vector3 threat = _target!.GlobalPosition;
        float maxRange = Unit.Weapon.Data.Range - 4f;

        if (Unit.CurrentCover is CoverPoint here && CoverSystem.Protects(here, threat)
            && here.Position.DistanceTo(threat) < maxRange)
            return;

        var cover = CoverSystem.Current?.FindCover(Unit, Unit.GlobalPosition, threat, CoverSearchRadius, 5f, maxRange);
        if (cover != null)
        {
            cover.Occupant = Unit;
            if (Unit.Destination.DistanceTo(cover.Position) > 0.3f || !Unit.HasDestination)
                Unit.MoveTo(cover.Position);
            return;
        }

        // No cover: close to fighting range, otherwise hold still and shoot.
        float dist = Unit.GlobalPosition.DistanceTo(threat);
        if (dist > PreferredRange + 3f) Unit.MoveTo(threat);
        else if (Unit.HasDestination) Unit.Stop();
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
        Unit.MoveTo(flankPoint);
        return true;
    }

    private void UpdateFlank(float dt)
    {
        _flankTimer -= dt;
        bool arrived = !Unit.HasDestination;
        bool tooClose = Unit.GlobalPosition.DistanceTo(_target!.GlobalPosition) < 8f;
        if (arrived || tooClose || _flankTimer <= 0f)
        {
            StopFlanking();
            ChoosePosition();
        }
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

    private void OnDamaged(DamageInfo info)
    {
        if (!Unit.IsAlive || info.Source is not Unit attacker || attacker.Faction == Unit.Faction) return;
        if (Perception.CanDetect(Unit, attacker, Perception.SightRange)) EnterCombat(attacker);
        else if (_state != State.Combat) BeginInvestigate(attacker.GlobalPosition);
    }
}
