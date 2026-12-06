using Godot;
using DisposableHeroes.Fx;

namespace DisposableHeroes.World;

/// <summary>Builds the battlefield ground material (Shaders/ground.gdshader) wired to the mission's paint layer.</summary>
public static class GroundMaterial
{
    private const string TextureDir = "res://Assets/Textures/Terrain/";

    public static ShaderMaterial Create(float halfExtent)
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/ground.gdshader") };
        mat.SetShaderParameter("grass_tex", GD.Load<Texture2D>(TextureDir + "jungle_grass_albedo.png"));
        mat.SetShaderParameter("dirt_tex", GD.Load<Texture2D>(TextureDir + "packed_dirt_albedo.png"));
        mat.SetShaderParameter("litter_tex", GD.Load<Texture2D>(TextureDir + "leaf_litter_albedo.png"));
        mat.SetShaderParameter("patch_noise", new NoiseTexture2D
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            Noise = new FastNoiseLite { Frequency = 0.012f, FractalOctaves = 3, Seed = 11 }
        });
        mat.SetShaderParameter("map_half_extent", halfExtent);

        if (GroundPaint.Current is GroundPaint paint)
        {
            paint.Configure(halfExtent);
            mat.SetShaderParameter("paint_mask", paint.Texture);
        }
        return mat;
    }
}
