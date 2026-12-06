using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Units;

/// <summary>
/// Decision-making for one of the player's soldiers. Movement comes from orders (SquadController);
/// this only decides what to shoot, in priority order:
///   1. ForcedFirePoint: the player is holding RMB. Shoots there, no questions asked.
///   2. FocusTarget: the enemy the player clicked, while it is visible and in range.
///   3. The nearest visible enemy (automatic return fire).
/// Holds fire if a squadmate is in the line of fire (except for forced fire: player's call).
/// </summary>
public partial class SoldierBrain : Node
{
    private const float ScanInterval = 0.2f;
    private const float AimToleranceDegrees = 12f;
    private const float FiringMoveSpeed = 0.7f;

    /// <summary>How far a soldier spots enemies on his own. Same as the enemy's sight: nobody gets a free first shot.</summary>
    [Export] public float SightRange { get; set; } = 24f;

    /// <summary>Delay between spotting a new target and opening fire. Veterans will get this lower.</summary>
    [Export] public float ReactionTime { get; set; } = 0.4f;

    public Unit Unit { get; private set; } = null!;

    /// <summary>Set every frame while the player holds fire; null otherwise.</summary>
    public Vector3? ForcedFirePoint { get; set; }

    /// <summary>The enemy the player told this soldier to shoot. Cleared when it dies.</summary>
    public Unit? FocusTarget { get; set; }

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
            Aim(forced, checkFriendlies: false);
            return;
        }

        float dt = (float)delta;
        _scanTimer -= dt;
        if (_scanTimer <= 0f)
        {
            _scanTimer = ScanInterval;
            var chosen = ChooseTarget();
            if (chosen != null && chosen != CurrentTarget)
                _reactionTimer = CurrentTarget == null ? ReactionTime * (float)GD.RandRange(0.8, 1.3) : ReactionTime * 0.5f;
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
            Aim(target.CenterMass, checkFriendlies: true);
        }
        else
        {
            CurrentTarget = null;
            Unit.LookTarget = null;
            Unit.SpeedMultiplier = 1f;
        }
    }

    private void Aim(Vector3 point, bool checkFriendlies)
    {
        Unit.LookTarget = point;
        Unit.SpeedMultiplier = FiringMoveSpeed;
        if (!Unit.IsFacing(point, AimToleranceDegrees)) return;
        if (checkFriendlies && !Perception.HasClearLineOfFire(Unit, point)) return;
        // Forced fire (no friendly check) is the player's responsibility: those bullets can hit squadmates.
        Unit.Weapon.TryFire(point, canHitFriendlies: !checkFriendlies);
    }

    private Unit? ChooseTarget()
    {
        if (FocusTarget != null && (!IsInstanceValid(FocusTarget) || !FocusTarget.IsAlive))
            FocusTarget = null;
        // A player-assigned target can be engaged out to full weapon range; spotting on your own is shorter.
        if (FocusTarget != null && Perception.CanSee(Unit, FocusTarget, Unit.Weapon.Data.Range))
            return FocusTarget;

        // Keep shooting the current target while it stays visible, rather than flicking between enemies.
        if (CurrentTarget is { IsAlive: true } current && Perception.CanSee(Unit, current, SightRange * 1.2f))
            return current;

        return Perception.FindNearestVisibleHostile(Unit, SightRange);
    }
}
