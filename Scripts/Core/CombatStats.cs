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

    public static void Reset()
    {
        CoverSaves = FoliagePenetrations = FoliageShredded = FlanksStarted = HitStops = 0;
    }

    public static string Summary() =>
        $"cover saves {CoverSaves}, foliage penetrations {FoliagePenetrations}, bushes shredded {FoliageShredded}, " +
        $"flanks {FlanksStarted}, hit-stops {HitStops}";
}
