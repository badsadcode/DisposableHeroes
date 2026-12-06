using System;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Units;

namespace DisposableHeroes.Core;

/// <summary>
/// Global notifications between systems (autoloaded as "EventBus").
/// Systems raise events here instead of holding references to each other.
/// Subscribers MUST unsubscribe in _ExitTree: this node outlives every mission.
/// </summary>
public partial class EventBus : Node
{
    public static EventBus Instance { get; private set; } = null!;

    /// <summary>A unit took damage (health already reduced). Fires before UnitDied.</summary>
    public event Action<Unit, DamageInfo>? UnitDamaged;

    /// <summary>A unit died.</summary>
    public event Action<Unit, DamageInfo>? UnitDied;

    /// <summary>A weapon was fired. Enemies use this to "hear" gunfire.</summary>
    public event Action<ShotEvent>? ShotFired;

    /// <summary>Something blew up: (position, radius).</summary>
    public event Action<Vector3, float>? Explosion;

    public override void _EnterTree() => Instance = this;

    public void RaiseUnitDamaged(Unit unit, DamageInfo info) => UnitDamaged?.Invoke(unit, info);
    public void RaiseUnitDied(Unit unit, DamageInfo info) => UnitDied?.Invoke(unit, info);
    public void RaiseShotFired(ShotEvent shot) => ShotFired?.Invoke(shot);
    public void RaiseExplosion(Vector3 position, float radius) => Explosion?.Invoke(position, radius);
}

/// <summary>A gunshot: where, by whom, and how far away it can be heard.</summary>
public readonly record struct ShotEvent(Vector3 Position, Faction Faction, float NoiseRadius, Unit Shooter);
