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
    public const uint Foliage = 1u << 4;        // blocks sight and soaks bullets, never blocks movement

    /// <summary>What always blocks vision. Foliage blocks it too, with exceptions: see Perception.</summary>
    public const uint SolidSightBlockers = World | Destructibles;

    /// <summary>What a bullet can hit.</summary>
    public const uint BulletHits = World | Destructibles | Foliage | Squad | Enemies;

    /// <summary>What the navmesh is baked against. Foliage is deliberately absent: you walk through bushes.</summary>
    public const uint NavigationObstacles = World | Destructibles;

    public static uint OfFaction(Faction f) => f switch
    {
        Faction.Squad => Squad,
        Faction.Junta => Enemies,
        _ => 0
    };
}
