using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;

namespace DisposableHeroes.Units;

/// <summary>
/// A junta soldier's decision-making. Three states:
///   Patrol      walk between patrol points (or stand guard), looking ahead within a field of view.
///   Investigate heard gunfire or got shot by someone unseen: go and look.
///   Combat      sees a squad soldier: close to preferred range, shoot in bursts after a reaction delay.
///               Loses sight → moves to last known position → gives up into Investigate.
/// Cover use, suppression and flanking arrive in Milestone 2.
/// </summary>
public partial class EnemyBrain : Node
{
    private enum State { Patrol, Investigate, Combat }

    [Export] public float SightRange { get; set; } = 24f;
    [Export] public float PatrolFieldOfView { get; set; } = 130f;
    [Export] public float PreferredRange { get; set; } = 14f;
    [Export] public float ReactionTime { get; set; } = 0.6f;
    [Export] public float AccuracyPenalty { get; set; } = 1.5f;
    [Export] public float PatrolSpeed { get; set; } = 0.4f;

    private const float ScanInterval = 0.2f;
    private const float RepathInterval = 0.6f;
    private const float GiveUpAfter = 4f;
    private const float LookAroundTime = 2.5f;

    public Unit Unit { get; private set; } = null!;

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
    private float _repathTimer;
    private float _lookAroundTimer;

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
        EventBus.Instance.ShotFired += OnShotHeard;
        _scanTimer = (float)GD.RandRange(0.0, ScanInterval);
        _home = Unit.GlobalPosition;
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance != null) EventBus.Instance.ShotFired -= OnShotHeard;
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
                if (Perception.FindNearestVisibleHostile(Unit, SightRange, fov) is Unit spotted)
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
        if (_state != State.Combat)
        {
            _reactionTimer = ReactionTime * (float)GD.RandRange(0.8, 1.4);
            _burstLeft = 0;
            _burstPause = 0f;
        }
        _state = State.Combat;
        _target = target;
        _lastKnown = target.GlobalPosition;
        _lostSightTimer = 0f;
        _repathTimer = 0f;
    }

    private void UpdateCombat(float dt)
    {
        if (_target == null || !IsInstanceValid(_target) || !_target.IsAlive)
        {
            if (Perception.FindNearestVisibleHostile(Unit, SightRange * 1.2f) is Unit next) EnterCombat(next);
            else BeginInvestigate(_lastKnown);
            return;
        }

        bool visible = Perception.CanSee(Unit, _target, SightRange * 1.3f);
        _repathTimer -= dt;

        if (!visible)
        {
            _lostSightTimer += dt;
            Unit.LookTarget = null;
            Unit.SpeedMultiplier = 1f;
            if (_repathTimer <= 0f)
            {
                _repathTimer = RepathInterval;
                Unit.MoveTo(_lastKnown);
            }
            if (_lostSightTimer > GiveUpAfter) BeginInvestigate(_lastKnown);
            return;
        }

        _lostSightTimer = 0f;
        _lastKnown = _target.GlobalPosition;
        Unit.LookTarget = _target.CenterMass;
        Unit.SpeedMultiplier = 0.8f;

        float dist = Unit.GlobalPosition.DistanceTo(_target.GlobalPosition);
        if (dist > PreferredRange + 3f)
        {
            if (_repathTimer <= 0f)
            {
                _repathTimer = RepathInterval;
                Unit.MoveTo(_target.GlobalPosition);
            }
        }
        else if (Unit.HasDestination)
        {
            Unit.Stop();
        }

        if (_reactionTimer > 0f)
        {
            _reactionTimer -= dt;
            return;
        }
        FireInBursts(dt);
    }

    private void FireInBursts(float dt)
    {
        if (_burstPause > 0f)
        {
            _burstPause -= dt;
            return;
        }
        if (_burstLeft <= 0) _burstLeft = (int)GD.RandRange(3, 6);

        Vector3 aim = _target!.CenterMass;
        if (!Unit.IsFacing(aim, 15f)) return;
        if (Unit.GlobalPosition.DistanceTo(aim) > Unit.Weapon.Data.Range) return;
        if (!Perception.HasClearLineOfFire(Unit, aim)) return;

        if (Unit.Weapon.TryFire(aim) && --_burstLeft <= 0)
            _burstPause = (float)GD.RandRange(0.6, 1.3);
    }

    // ---- Stimuli ----

    private void OnShotHeard(ShotEvent shot)
    {
        if (!Unit.IsAlive || _state == State.Combat) return;
        float dist = Unit.GlobalPosition.DistanceTo(shot.Position);
        if (dist > shot.NoiseRadius) return;
        // Already heading that way: don't re-path on every shot of a burst.
        if (_state == State.Investigate && _lastKnown.DistanceTo(shot.Position) < 8f) return;

        // Enemy fire: go towards the shooter (roughly). Friendly fire nearby: a comrade is fighting, go help.
        Vector3 jitter = new((float)GD.RandRange(-3.0, 3.0), 0f, (float)GD.RandRange(-3.0, 3.0));
        if (shot.Faction != Unit.Faction || dist < 15f)
            BeginInvestigate(shot.Position + jitter);
    }

    private void OnDamaged(DamageInfo info)
    {
        if (!Unit.IsAlive || info.Source is not Unit attacker || attacker.Faction == Unit.Faction) return;
        if (Perception.CanSee(Unit, attacker, SightRange * 1.5f)) EnterCombat(attacker);
        else if (_state != State.Combat) BeginInvestigate(attacker.GlobalPosition);
    }
}
