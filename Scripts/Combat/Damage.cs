using Godot;

namespace DisposableHeroes.Combat;

public enum DamageKind
{
    Bullet,
    Explosive
}

/// <summary>One hit: how much, where, which way it was travelling, and who caused it.</summary>
public readonly record struct DamageInfo(float Amount, Vector3 Point, Vector3 Direction, Node? Source, DamageKind Kind);

/// <summary>
/// Anything that can be hurt: units now, destructible props and vehicles later.
/// The ONE damage pipeline: weapons and explosions only ever talk to this interface.
/// </summary>
public interface IDamageable
{
    Faction Faction { get; }
    bool IsAlive { get; }
    void ApplyDamage(DamageInfo info);
}
