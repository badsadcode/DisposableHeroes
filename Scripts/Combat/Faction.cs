namespace DisposableHeroes.Combat;

/// <summary>Which side something is on. Values are stored in scenes: don't reorder.</summary>
public enum Faction
{
    Squad = 0,
    Junta = 1,
    /// <summary>The world itself: foliage, props, barrels.</summary>
    Neutral = 2
}
