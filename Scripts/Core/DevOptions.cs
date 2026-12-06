using System.Globalization;
using Godot;

namespace DisposableHeroes.Core;

/// <summary>
/// Developer command-line switches, passed after "--" on the Godot command line:
///   --screenshot=&lt;abs path.png&gt;   save a screenshot after --screenshot-delay seconds, then quit
///   --screenshot-delay=&lt;sec&gt;       default 4
///   --auto-advance                 order the whole squad to the level's DevAdvanceTarget at start
///   --quit-after=&lt;sec&gt;             quit after N seconds (works headless; prints a combat summary)
///   --steer-test                   simulate holding the move button while sweeping the cursor in an arc
///   --no-enemies                   spawn no enemies (movement tests)
///   --order-test=hut|wall          order the squad into the west hut / behind the long wall, report who's where
///   --blast-test=grenade|barrels   throw a grenade 14 m ahead at 2.5 s / blow the village fuel drums at 3 s
/// Used by Sage to verify builds without clicking around.
/// </summary>
public static class DevOptions
{
    public static string? ScreenshotPath { get; }
    public static float ScreenshotDelay { get; } = 4f;
    public static bool AutoAdvance { get; }
    public static float QuitAfter { get; } = -1f;
    public static bool SteerTest { get; }
    public static bool NoEnemies { get; }
    public static string? OrderTest { get; }
    public static string? BlastTest { get; }

    static DevOptions()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--screenshot="))
                ScreenshotPath = arg["--screenshot=".Length..];
            else if (arg.StartsWith("--screenshot-delay="))
                ScreenshotDelay = ParseFloat(arg["--screenshot-delay=".Length..], ScreenshotDelay);
            else if (arg == "--auto-advance")
                AutoAdvance = true;
            else if (arg == "--steer-test")
                SteerTest = true;
            else if (arg == "--no-enemies")
                NoEnemies = true;
            else if (arg.StartsWith("--order-test="))
                OrderTest = arg["--order-test=".Length..];
            else if (arg.StartsWith("--blast-test="))
                BlastTest = arg["--blast-test=".Length..];
            else if (arg.StartsWith("--quit-after="))
                QuitAfter = ParseFloat(arg["--quit-after=".Length..], QuitAfter);
        }
    }

    private static float ParseFloat(string s, float fallback) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
}
