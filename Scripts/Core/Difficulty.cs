using System.Linq;
using Godot;

namespace DisposableHeroes.Core;

/// <summary>
/// Difficulty presets: one place that scales how tough enemies are and how hard they hit.
///   Normal (default): enemies drop in ~3 rifle hits, your soldiers survive ~8.
///   Hardcore: symmetric. Both sides drop in ~5 hits, and cover makes enemies feel like it's more.
/// Picked with the --hardcore launch switch until there's a settings menu.
/// (Playtest: with symmetric numbers, enemies in cover felt like bullet sponges while the squad melted.)
/// </summary>
public static class Difficulty
{
    public enum Level { Normal, Hardcore }

    public static Level Current { get; set; } =
        OS.GetCmdlineUserArgs().Contains("--hardcore") ? Level.Hardcore : Level.Normal;

    /// <summary>Multiplies every enemy's maximum health.</summary>
    public static float EnemyHealthMultiplier => Current == Level.Hardcore ? 1f : 0.55f;

    /// <summary>Multiplies all damage dealt to the player's squad.</summary>
    public static float DamageToSquadMultiplier => Current == Level.Hardcore ? 1f : 0.75f;
}
