using Godot;

namespace DisposableHeroes.Combat;

/// <summary>Tuning for one weapon type. Lives in Data/Weapons/*.tres.</summary>
[GlobalClass]
public partial class WeaponData : Resource
{
    [Export] public string DisplayName { get; set; } = "Rifle";
    [Export] public float Damage { get; set; } = 20f;
    /// <summary>Seconds between shots.</summary>
    [Export] public float FireInterval { get; set; } = 0.14f;
    [Export] public float Range { get; set; } = 28f;
    /// <summary>Random yaw spread per shot, in degrees (pitch gets 40% of it).</summary>
    [Export] public float SpreadDegrees { get; set; } = 2f;
    /// <summary>
    /// Rounds before a reload. 0 = bottomless: no reloads at all. (Playtest: the rifle's invisible reloads made
    /// the whole squad go quiet together ~30% of a firefight and felt like input lag. Reloads are for heavy
    /// weapons, and only with a visible indicator.)
    /// </summary>
    [Export] public int MagazineSize { get; set; } = 0;
    [Export] public float ReloadSeconds { get; set; } = 1.6f;
    /// <summary>How far away enemies can hear this weapon (metres).</summary>
    [Export] public float NoiseRadius { get; set; } = 34f;
}
