using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Missions;

/// <summary>
/// Game-feel reactions to combat events, kept in one place so they're easy to tune:
///   · a squad kill: a few frames of hit-stop and a small camera kick
///   · a squad soldier dies: a heavier camera jolt
/// </summary>
public partial class FeedbackDirector : Node
{
    [Export] public float KillHitStopSeconds { get; set; } = 0.045f;
    [Export] public float KillTrauma { get; set; } = 0.12f;
    [Export] public float SquadDeathTrauma { get; set; } = 0.45f;

    public TacticalCamera? Camera { get; set; }

    private bool _hitStopActive;

    public override void _Ready()
    {
        EventBus.Instance.UnitDied += OnUnitDied;
        EventBus.Instance.Explosion += OnExplosion;
    }

    /// <summary>The camera feels a blast: hard up close, a nudge from across the map.</summary>
    private void OnExplosion(Vector3 position, float radius)
    {
        if (Camera == null) return;
        float d = position.DistanceTo(Core.Sfx.ListenerPosition);
        Camera.AddTrauma(Mathf.Clamp(0.75f - d / 45f, 0.08f, 0.75f) * Mathf.Clamp(radius / 5.5f, 0.6f, 1.4f));
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance != null)
        {
            EventBus.Instance.UnitDied -= OnUnitDied;
            EventBus.Instance.Explosion -= OnExplosion;
        }
        Engine.TimeScale = 1.0; // never leave the game in slow motion
    }

    private void OnUnitDied(Unit unit, DamageInfo info)
    {
        if (unit.Faction == Faction.Squad)
        {
            Camera?.AddTrauma(SquadDeathTrauma);
            return;
        }
        if (info.Source is Unit { Faction: Faction.Squad })
        {
            Camera?.AddTrauma(KillTrauma);
            HitStop(KillHitStopSeconds);
        }
    }

    private void HitStop(float seconds)
    {
        if (_hitStopActive) return;
        _hitStopActive = true;
        CombatStats.HitStops++;
        Engine.TimeScale = 0.05;
        // A real-time timer: it must tick while game time is nearly frozen.
        GetTree().CreateTimer(seconds, processAlways: true, processInPhysics: false, ignoreTimeScale: true)
            .Timeout += () =>
            {
                Engine.TimeScale = 1.0;
                _hitStopActive = false;
            };
    }
}
