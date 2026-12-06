using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Units;

namespace DisposableHeroes.Squad;

/// <summary>A named group of soldiers that is selected and ordered together.</summary>
public sealed class Fireteam
{
    public string Name { get; }
    public Color Color { get; }
    public List<Unit> Members { get; } = new();

    /// <summary>Ring material when the team is selected / not selected. Shared by all members.</summary>
    public StandardMaterial3D SelectedRing { get; }
    public StandardMaterial3D IdleRing { get; }

    public Fireteam(string name, Color color)
    {
        Name = name;
        Color = color;
        SelectedRing = RingMaterial(color, 1f);
        IdleRing = RingMaterial(color, 0.3f);
    }

    public IEnumerable<Unit> Alive => Members.Where(m => m.IsAlive);
    public bool IsWipedOut => Members.All(m => !m.IsAlive);

    private static StandardMaterial3D RingMaterial(Color c, float alpha) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(c, alpha)
    };
}
