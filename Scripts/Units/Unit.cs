using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.World;

namespace DisposableHeroes.Units;

/// <summary>
/// A soldier's body, squad or enemy: walks the navmesh, turns, takes damage, dies, and keeps the
/// combat state everyone else reads: revealed-by-firing, suppression, and the cover it's standing in.
/// It makes no decisions. A brain child node (SoldierBrain / EnemyBrain) tells it where to go and what to shoot.
///
/// Expected children (see Scenes/Units/Unit.tscn):
///   Health, NavAgent (NavigationAgent3D), Visual (Node3D) with Visual/Weapon, optional SelectionRing.
/// Facing convention: forward is -Z.
/// </summary>
public partial class Unit : CharacterBody3D, IDamageable
{
    private const float Gravity = 20f;
    private const float RevealSeconds = 1.5f;
    private const float SuppressionDecayDelay = 0.6f;
    private const float SuppressionDecayPerSecond = 0.45f;
    private const float CoverCheckInterval = 0.25f;
    private const float ArriveDistance = 0.35f;
    private const float SlowDownDistance = 0.8f;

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
    public bool IsMoving => HasDestination && Velocity.LengthSquared() > 0.5f;
    public Vector3 CenterMass => GlobalPosition + Vector3.Up * 1.0f;
    public Vector3 EyePosition => GlobalPosition + Vector3.Up * 1.45f;
    public Vector3 Forward => -GlobalTransform.Basis.Z;

    // ---- Combat state ----

    /// <summary>Seconds since game start when this unit last fired.</summary>
    public float LastShotTime { get; set; } = -100f;

    /// <summary>Fired recently: detectable through foliage by anyone in earshot.</summary>
    public bool IsRevealed => Now - LastShotTime < RevealSeconds;

    /// <summary>0..1. Rises with near misses and hits, decays when the shooting stops. Ruins aim and nerve.</summary>
    public float Suppression { get; private set; }
    public bool IsPinned => Suppression > 0.6f;

    /// <summary>The cover point this unit is standing at (only while not moving).</summary>
    public CoverPoint? CurrentCover { get; private set; }

    /// <summary>False while the player's squad can't see this unit (fog of war). Squad units are always visible.</summary>
    public bool VisibleToPlayer { get; private set; } = true;

    public static float Now => Time.GetTicksMsec() / 1000f;

    private Node3D _visual = null!;
    private MeshInstance3D? _selectionRing;
    private bool _navReady;
    private Tween? _hitTween;
    private float _lastSuppressedAt = -100f;
    private float _coverTimer;

    public override void _Ready()
    {
        Health = GetNode<Health>("Health");
        Agent = GetNode<NavigationAgent3D>("NavAgent");
        _visual = GetNode<Node3D>("Visual");
        Weapon = GetNode<Weapon>("Visual/Weapon");
        _selectionRing = GetNodeOrNull<MeshInstance3D>("SelectionRing");

        Weapon.Initialize(this);
        if (Faction == Faction.Junta) Health.SetMax(Health.Max * Difficulty.EnemyHealthMultiplier);
        Agent.MaxSpeed = MoveSpeed;
        Agent.VelocityComputed += OnVelocityComputed;
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;
        AddToGroup(Groups.Units);
        _coverTimer = (float)GD.RandRange(0.0, CoverCheckInterval);
    }

    // ---- Orders (called by brains / squad controller) ----

    public void MoveTo(Vector3 point)
    {
        if (!IsAlive) return;
        Destination = point;
        Agent.TargetPosition = point;
        HasDestination = true;
        CurrentCover = null;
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

    /// <summary>Fog of war: hides the unit from the player's view (it's still there, still shooting).</summary>
    public void SetVisibleToPlayer(bool visible)
    {
        if (VisibleToPlayer == visible) return;
        VisibleToPlayer = visible;
        _visual.Visible = visible;
    }

    // ---- Suppression & cover ----

    public void AddSuppression(float amount)
    {
        if (!IsAlive) return;
        Suppression = Mathf.Min(1f, Suppression + amount);
        _lastSuppressedAt = Now;
    }

    /// <summary>
    /// Chance (0..1) that a bullet from <paramref name="shooterPosition"/> is stopped by this unit's cover.
    /// Units leaning out to shoot are more exposed than units keeping their heads down.
    /// </summary>
    public float CoverProtectionAgainst(Vector3 shooterPosition)
    {
        if (CurrentCover == null || IsMoving || !CoverSystem.Protects(CurrentCover, shooterPosition)) return 0f;
        // The angle says "covered"; check the obstacle is REALLY between us. Aim low (hips): that's what the
        // sandbag or wall hides. (Playtest: angle-only cover ate bullets with nothing visibly in the way.)
        var query = PhysicsRayQueryParameters3D.Create(shooterPosition, GlobalPosition + Vector3.Up * 0.5f,
            PhysicsLayers.SolidSightBlockers);
        if (GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0) return 0f;
        bool shooting = Now - LastShotTime < 0.6f;
        return CurrentCover.High ? (shooting ? 0.55f : 0.9f) : (shooting ? 0.45f : 0.75f);
    }

    // ---- IDamageable ----

    public void ApplyDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        if (Faction == Faction.Squad) info = info with { Amount = info.Amount * Difficulty.DamageToSquadMultiplier };
        Health.Apply(info);
    }

    // ---- Per-frame ----

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        float dt = (float)delta;

        // Orders wait until the navigation map really answers (see NavigationUtil.IsMapLive).
        if (!_navReady)
            _navReady = NavigationUtil.IsMapLive(Agent.GetNavigationMap());

        Vector3 desired = Vector3.Zero;
        if (HasDestination && _navReady)
        {
            // Arrival is judged on the ground plane. The navmesh surface floats ~0.5 m above the collision
            // floor, so the agent's own 3D check (IsNavigationFinished) could stay false forever, a few cm from
            // the goal, steering at full speed in a direction that flips every frame: the "twitching" soldiers.
            if (FlatDistance(GlobalPosition, Destination) < ArriveDistance || Agent.IsNavigationFinished())
            {
                HasDestination = false;
            }
            else
            {
                Vector3 to = Agent.GetNextPathPosition() - GlobalPosition;
                to.Y = 0f;
                if (to.LengthSquared() > 0.0001f)
                {
                    // Ease in over the last stretch instead of arriving at full speed.
                    float slow = Mathf.Clamp(FlatDistance(GlobalPosition, Destination) / SlowDownDistance, 0.25f, 1f);
                    desired = to.Normalized() * MoveSpeed * SpeedMultiplier * slow;
                }
            }
        }

        // With avoidance on, the agent answers through VelocityComputed with a velocity that steers around others.
        if (Agent.AvoidanceEnabled) Agent.Velocity = desired;
        else ApplyMovement(desired);

        UpdateFacing(dt, desired);
        UpdateSuppression(dt);
        UpdateCover(dt);
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private void UpdateSuppression(float dt)
    {
        if (Suppression > 0f && Now - _lastSuppressedAt > SuppressionDecayDelay)
            Suppression = Mathf.Max(0f, Suppression - SuppressionDecayPerSecond * dt);
    }

    private void UpdateCover(float dt)
    {
        _coverTimer -= dt;
        if (_coverTimer > 0f) return;
        _coverTimer = CoverCheckInterval;
        CurrentCover = HasDestination ? null : CoverSystem.Current?.CoverAt(GlobalPosition);
        if (CurrentCover != null) CurrentCover.Occupant = this;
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
        AddSuppression(0.3f);
        if (VisibleToPlayer || Faction == Faction.Squad)
        {
            float gore = Health.IsDead ? (info.Kind == DamageKind.Explosive ? 4.5f : 2.4f) : (info.Kind == DamageKind.Explosive ? 2f : 1f);
            FxManager.Current?.BloodBurst(info.Point, info.Direction, gore);
            FxManager.Current?.Splatter.Spray(info.Point, info.Direction, gore);
        }
        Sfx.Play3D(Health.IsDead ? SfxId.Death : SfxId.FleshHit, info.Point);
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
        CurrentCover = null;
        Suppression = 0f;
        Agent.AvoidanceEnabled = false;
        Velocity = Vector3.Zero;
        CollisionLayer = 0;
        SetSelectionRing(null);
        SetVisibleToPlayer(true); // bodies stay on the map for everyone to see
        FxManager.Current?.Paint.Splat(GlobalPosition, info.Kind == DamageKind.Explosive ? 1.1f : 0.7f,
            GroundPaint.Channel.Blood, 0.6f); // the pool he leaves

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
