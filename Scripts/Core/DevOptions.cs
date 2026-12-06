using System.Globalization;
using Godot;

namespace DisposableHeroes.Core;

/// <summary>
/// Developer command-line switches, passed after "--" on the Godot command line:
///   --screenshot=&lt;abs path.png&gt;   save a screenshot after --screenshot-delay seconds, then quit
///   --screenshot-delay=&lt;sec&gt;       default 4
///   --auto-advance                 order the whole squad to the level's DevAdvanceTarget at start
///   --quit-after=&lt;sec&gt;             quit after N seconds (works headless; prints a combat summary)
/// Used by Sage to verify builds without clicking around.
/// </summary>
public static class DevOptions
{
    public static string? ScreenshotPath { get; }
    public static float ScreenshotDelay { get; } = 4f;
    public static bool AutoAdvance { get; }
    public static float QuitAfter { get; } = -1f;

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
            else if (arg.StartsWith("--quit-after="))
                QuitAfter = ParseFloat(arg["--quit-after=".Length..], QuitAfter);
        }
    }

    private static float ParseFloat(string s, float fallback) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
}
