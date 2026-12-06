using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Units;

/// <summary>
/// Decision-making for one of the player's soldiers. Movement comes from orders (SquadController);
/// this only decides what to shoot:
///   · ForcedFirePoint: the player is holding fire. Shoot there, nothing else. Bullets pass through
///     squadmates harmlessly, so nobody holds fire for a mate in the way: the player said shoot.
///   · Otherwise, only if AutoFire is on (the team the player is NOT controlling): return fire at the
///     nearest detectable enemy, seen or heard firing nearby.
/// (Playtest: automatic fire on the controlled team was confusing. The team you control shoots when you say so.)
/// </summary>
public partial class SoldierBrain : Node
{
    private const float ScanInterval = 0.2f;
    private const float AimToleranceDegrees = 12f;
    private const float FiringMoveSpeed = 0.75f;

    /// <summary>Delay between spotting a new target and opening fire. Veterans will get this lower.</summary>
    [Export] public float ReactionTime { get; set; } = 0.4f;

    public Unit Unit { get; private set; } = null!;

    /// <summary>Set every frame while the player holds fire; null otherwise.</summary>
    public Vector3? ForcedFirePoint { get; set; }

    /// <summary>Shoot back on his own. Off while the player is controlling this soldier's team.</summary>
    public bool AutoFire { get; set; }

    public Unit? CurrentTarget { get; private set; }

    private float _scanTimer;
    private float _reactionTimer;

    public override void _Ready()
    {
        Unit = GetParent<Unit>();
        _scanTimer = (float)GD.RandRange(0.0, ScanInterval); // spread raycasts across frames
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Unit.IsAlive) return;

        if (ForcedFirePoint is Vector3 forced)
        {
            CurrentTarget = null;
            Aim(forced, holdForFriendlies: false);
            return;
        }

        if (!AutoFire)
        {
            StandDown();
            return;
        }

        float dt = (float)delta;
        _scanTimer -= dt;
        if (_scanTimer <= 0f)
        {
            _scanTimer = ScanInterval;
            var chosen = ChooseTarget();
            if (chosen != null && chosen != CurrentTarget)
                _reactionTimer = (CurrentTarget == null ? ReactionTime * (float)GD.RandRange(0.8, 1.3) : ReactionTime * 0.5f)
                                 * (1f + Unit.Suppression); // rattled soldiers react slower
            CurrentTarget = chosen;
        }

        if (CurrentTarget is { IsAlive: true } target)
        {
            if (_reactionTimer > 0f)
            {
                _reactionTimer -= dt;
                Unit.LookTarget = target.CenterMass; // turn toward the threat while reacting
                return;
            }
            Aim(target.CenterMass, holdForFriendlies: true);
        }
        else
        {
            StandDown();
        }
    }

    private void StandDown()
    {
        CurrentTarget = null;
        Unit.LookTarget = null;
        Unit.SpeedMultiplier = 1f;
    }

    private void Aim(Vector3 point, bool holdForFriendlies)
    {
        Unit.LookTarget = point;
        Unit.SpeedMultiplier = FiringMoveSpeed;
        if (!Unit.IsFacing(point, AimToleranceDegrees)) return;
        // Automatic fire doesn't shoot "through" a mate (it would look daft); ordered fire does.
        if (holdForFriendlies && !Perception.HasClearLineOfFire(Unit, point)) return;
        Unit.Weapon.TryFire(point);
    }

    private Unit? ChooseTarget()
    {
        // Keep shooting the current target while it stays detectable, rather than flicking between enemies.
        if (CurrentTarget is { IsAlive: true } current && Perception.CanDetect(Unit, current, Perception.SightRange))
            return current;
        return Perception.FindNearestDetectableHostile(Unit, Perception.SightRange);
    }
}
