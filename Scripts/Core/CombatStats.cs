namespace DisposableHeroes.Core;

/// <summary>
/// Counters for tuning and automated checks: is cover saving lives, do enemies flank, do bullets get through
/// foliage? Printed in the dev summary. Reset at mission start. Not gameplay state.
/// </summary>
public static class CombatStats
{
    public static int CoverSaves;
    public static int FoliagePenetrations;
    public static int FoliageShredded;
    public static int FlanksStarted;
    public static int HitStops;
    public static int Explosions;
    public static int GrenadesThrown;
    public static int WallsDestroyed;
    public static int NavRebakes;
    /// <summary>Bullets reaching an enemy who was in effective cover vs out in the open.</summary>
    public static int EnemyShotsInCover, EnemyShotsExposed;

    public static void Reset()
    {
        CoverSaves = FoliagePenetrations = FoliageShredded = FlanksStarted = HitStops = Explosions = GrenadesThrown = WallsDestroyed = NavRebakes = EnemyShotsInCover = EnemyShotsExposed = 0;
    }

    public static string Summary() =>
        $"cover saves {CoverSaves}, foliage penetrations {FoliagePenetrations}, bushes shredded {FoliageShredded}, " +
        $"flanks {FlanksStarted}, hit-stops {HitStops}, grenades {GrenadesThrown}, explosions {Explosions}, walls destroyed {WallsDestroyed}, nav rebakes {NavRebakes}, " +
        $"shots at enemies: in cover {EnemyShotsInCover}, exposed {EnemyShotsExposed} " +
        $"({(EnemyShotsInCover + EnemyShotsExposed > 0 ? 100 * EnemyShotsInCover / (EnemyShotsInCover + EnemyShotsExposed) : 0)}% in cover)";
}
