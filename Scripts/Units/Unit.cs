using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;

namespace DisposableHeroes.Units;

/// <summary>
/// A soldier's body, squad or enemy: walks the navmesh, turns, takes damage, dies.
/// It makes no decisions. A brain child node (SoldierBrain / EnemyBrain) tells it where to go and what to shoot.
///
/// Expected children (see Scenes/Units/Unit.tscn):
///   Health, NavAgent (NavigationAgent3D), Visual (Node3D) with Visual/Weapon, optional SelectionRing.
/// Facing convention: forward is -Z.
/// </summary>
public partial class Unit : CharacterBody3D, IDamageable
{
    private const float Gravity = 20f;

    [Export] public Faction Faction { get; set; } = Faction.Squad;
    [Export] public float MoveSpeed { get; set; } = 6.5f;
    [Export] public float TurnSpeed { get; set; } = 12f;

    public string DisplayName { get; set; } = "Unit";
    public Health Health { get; private set; } = null!;
    public Weapon Weapon { get; private set; } = null!;
    public NavigationAgent3D Agent { get; private set; } = null!;

    public bool IsAlive => !Health.IsDead;

    /// <summary>A point to face (aiming). Null = face the direction of movement.</summary>
    public Vector3? LookTarget { get; set; }

    /// <summary>Set by brains each frame, e.g. slower while shooting.</summary>
    public float SpeedMultiplier { get; set; } = 1f;

    public bool HasDestination { get; private set; }
    public Vector3 Destination { get; private set; }
    public Vector3 CenterMass => GlobalPosition + Vector3.Up * 1.0f;
    public Vector3 EyePosition => GlobalPosition + Vector3.Up * 1.45f;
    public Vector3 Forward => -GlobalTransform.Basis.Z;

    private Node3D _visual = null!;
    private MeshInstance3D? _selectionRing;
    private bool _navReady;
    private Tween? _hitTween;

    public override void _Ready()
    {
        Health = GetNode<Health>("Health");
        Agent = GetNode<NavigationAgent3D>("NavAgent");
        _visual = GetNode<Node3D>("Visual");
        Weapon = GetNode<Weapon>("Visual/Weapon");
        _selectionRing = GetNodeOrNull<MeshInstance3D>("SelectionRing");

        Weapon.Initialize(this);
        Agent.MaxSpeed = MoveSpeed;
        Agent.VelocityComputed += OnVelocityComputed;
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;
        AddToGroup(Groups.Units);
    }

    // ---- Orders (called by brains / squad controller) ----

    public void MoveTo(Vector3 point)
    {
        if (!IsAlive) return;
        Destination = point;
        Agent.TargetPosition = point;
        HasDestination = true;
    }

    public void Stop()
    {
        HasDestination = false;
        Agent.TargetPosition = GlobalPosition;
    }

    /// <summary>True if the unit's facing is within <paramref name="maxDegrees"/> of <paramref name="point"/>.</summary>
    public bool IsFacing(Vector3 point, float maxDegrees = 20f) =>
        Perception.IsInFieldOfView(this, point, maxDegrees * 2f);

    /// <summary>Shows the ground ring with the given material, or hides it when null.</summary>
    public void SetSelectionRing(Material? material)
    {
        if (_selectionRing == null) return;
        _selectionRing.Visible = material != null && IsAlive;
        _selectionRing.MaterialOverride = material;
    }

    // ---- IDamageable ----

    public void ApplyDamage(DamageInfo info)
    {
        if (IsAlive) Health.Apply(info);
    }

    // ---- Movement ----

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        float dt = (float)delta;

        // The navigation map isn't usable until the server has synced it once.
        if (!_navReady)
            _navReady = NavigationServer3D.MapGetIterationId(Agent.GetNavigationMap()) > 0;

        Vector3 desired = Vector3.Zero;
        if (HasDestination && _navReady)
        {
            if (Agent.IsNavigationFinished())
            {
                HasDestination = false;
            }
            else
            {
                Vector3 to = Agent.GetNextPathPosition() - GlobalPosition;
                to.Y = 0f;
                if (to.LengthSquared() > 0.0001f)
                    desired = to.Normalized() * MoveSpeed * SpeedMultiplier;
            }
        }

        // With avoidance on, the agent answers through VelocityComputed with a velocity that steers around others.
        if (Agent.AvoidanceEnabled) Agent.Velocity = desired;
        else ApplyMovement(desired);

        UpdateFacing(dt, desired);
    }

    private void OnVelocityComputed(Vector3 safeVelocity)
    {
        if (IsAlive) ApplyMovement(safeVelocity);
    }

    private void ApplyMovement(Vector3 horizontal)
    {
        float dt = (float)GetPhysicsProcessDeltaTime();
        float vy = IsOnFloor() ? -0.1f : Velocity.Y - Gravity * dt;
        Velocity = new Vector3(horizontal.X, vy, horizontal.Z);
        MoveAndSlide();
    }

    private void UpdateFacing(float dt, Vector3 moveVelocity)
    {
        Vector3 dir = LookTarget is Vector3 look ? look - GlobalPosition : moveVelocity;
        dir.Y = 0f;
        if (dir.LengthSquared() < 0.0004f) return;
        float yaw = Mathf.Atan2(-dir.X, -dir.Z);
        Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, yaw, Mathf.Min(1f, dt * TurnSpeed)), 0f);
    }

    // ---- Damage & death ----

    private void OnDamaged(DamageInfo info)
    {
        FxManager.Current?.BloodBurst(info.Point, info.Direction, Health.IsDead ? 2.4f : 1f);
        PunchVisual();
        EventBus.Instance?.RaiseUnitDamaged(this, info);
    }

    private void PunchVisual()
    {
        _hitTween?.Kill();
        _visual.Scale = new Vector3(1.18f, 0.86f, 1.18f);
        _hitTween = CreateTween();
        _hitTween.TweenProperty(_visual, "scale", Vector3.One, 0.14f)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    private void OnDied(DamageInfo info)
    {
        HasDestination = false;
        LookTarget = null;
        Agent.AvoidanceEnabled = false;
        Velocity = Vector3.Zero;
        CollisionLayer = 0;
        SetSelectionRing(null);

        // Face the shot, then topple backwards along it.
        Vector3 d = info.Direction;
        d.Y = 0f;
        if (d.LengthSquared() > 0.001f)
            Rotation = new Vector3(0f, Mathf.Atan2(d.X, d.Z), 0f);

        _hitTween?.Kill();
        _visual.Scale = Vector3.One;
        var fall = CreateTween().SetParallel(true);
        fall.TweenProperty(_visual, "rotation:x", Mathf.Pi * 0.5f, 0.38f)
            .SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        fall.TweenProperty(_visual, "position:y", 0.3f, 0.38f);

        EventBus.Instance?.RaiseUnitDied(this, info);
    }
}
