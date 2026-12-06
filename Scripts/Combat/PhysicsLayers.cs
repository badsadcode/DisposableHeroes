namespace DisposableHeroes.Combat;

/// <summary>
/// Physics layer bitmasks. Must match [layer_names] in project.godot.
/// </summary>
public static class PhysicsLayers
{
    public const uint World = 1u << 0;          // terrain, rocks, walls
    public const uint Squad = 1u << 1;
    public const uint Enemies = 1u << 2;
    public const uint Destructibles = 1u << 3;  // props that break (M3)
    public const uint Foliage = 1u << 4;        // blocks sight, not movement (M2)

    /// <summary>What blocks vision. Foliage joins this in Milestone 2.</summary>
    public const uint SightBlockers = World | Destructibles;

    /// <summary>What a bullet can hit.</summary>
    public const uint BulletHits = World | Destructibles | Squad | Enemies;

    public static uint OfFaction(Faction f) => f == Faction.Squad ? Squad : Enemies;
    public static uint HostileTo(Faction f) => f == Faction.Squad ? Enemies : Squad;
}
