using Godot;

namespace DisposableHeroes.World;

/// <summary>Shared materials for the jungle (Shaders/foliage.gdshader), created once and reused by every plant.</summary>
public static class JungleMaterials
{
    private static ShaderMaterial? _leaves, _grass, _fronds;
    private static StandardMaterial3D? _bark, _rock;

    /// <summary>Ferns and bushes: moderate sway.</summary>
    public static ShaderMaterial Leaves => _leaves ??= Foliage(0.1f, 1.2f,
        new Color(0.08f, 0.19f, 0.05f), new Color(0.28f, 0.45f, 0.12f));

    /// <summary>Grass tufts: quick, small sway, lighter tips.</summary>
    public static ShaderMaterial Grass => _grass ??= Foliage(0.06f, 1.9f,
        new Color(0.16f, 0.24f, 0.07f), new Color(0.42f, 0.5f, 0.2f));

    /// <summary>Palm fronds: big, slow sway.</summary>
    public static ShaderMaterial Fronds => _fronds ??= Foliage(0.22f, 0.8f,
        new Color(0.1f, 0.22f, 0.06f), new Color(0.36f, 0.5f, 0.16f));

    public static StandardMaterial3D Bark => _bark ??= new StandardMaterial3D
    {
        AlbedoTexture = GD.Load<Texture2D>("res://Assets/Textures/Nature/tropical_bark_albedo.png"),
        Roughness = 0.95f
    };

    public static StandardMaterial3D Rock => _rock ??= new StandardMaterial3D
    {
        AlbedoTexture = GD.Load<Texture2D>("res://Assets/Textures/Structures/weathered_concrete_albedo.png"),
        AlbedoColor = new Color(0.78f, 0.78f, 0.74f),
        Uv1Triplanar = true,
        Uv1Scale = new Vector3(0.4f, 0.4f, 0.4f),
        Roughness = 0.92f
    };

    private static ShaderMaterial Foliage(float sway, float speed, Color baseColor, Color tipColor)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/foliage.gdshader") };
        m.SetShaderParameter("sway", sway);
        m.SetShaderParameter("sway_speed", speed);
        m.SetShaderParameter("base_color", baseColor);
        m.SetShaderParameter("tip_color", tipColor);
        return m;
    }

    /// <summary>Drops the shared materials. Call once at game shutdown (they outlive missions on purpose).</summary>
    public static void Release()
    {
        _leaves?.Dispose(); _grass?.Dispose(); _fronds?.Dispose(); _bark?.Dispose(); _rock?.Dispose();
        _leaves = _grass = _fronds = null;
        _bark = _rock = null;
    }

    /// <summary>A random leafy tint around white, for per-plant variety.</summary>
    public static Color RandomTint(RandomNumberGenerator rng) =>
        new(rng.RandfRange(0.82f, 1.1f), rng.RandfRange(0.88f, 1.12f), rng.RandfRange(0.75f, 1.0f));
}
