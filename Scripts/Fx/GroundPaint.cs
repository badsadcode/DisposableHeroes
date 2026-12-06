using Godot;

namespace DisposableHeroes.Fx;

/// <summary>
/// The battlefield's memory: a world-space texture over the whole map that the ground shader reads.
///   R = blood, G = scorch. Values only ever go up: nothing is washed away during a mission.
/// Painted on the CPU in blocky texels (~20 cm each over a 100 m map) and uploaded to the GPU at most
/// <see cref="UploadsPerSecond"/> times a second. Unlimited marks at a fixed cost, which decals can't do.
/// </summary>
public partial class GroundPaint : Node
{
    public enum Channel { Blood = 0, Scorch = 1 }

    public static GroundPaint? Current { get; private set; }

    [Export] public int Resolution { get; set; } = 512;
    [Export] public float UploadsPerSecond { get; set; } = 15f;

    public ImageTexture Texture { get; private set; } = null!;
    public float HalfExtent { get; private set; } = 50f;

    private Image _image = null!;
    private bool _dirty;
    private float _uploadTimer;

    public override void _EnterTree()
    {
        Current = this;
        _image = Image.CreateEmpty(Resolution, Resolution, false, Image.Format.Rgba8);
        _image.Fill(new Color(0f, 0f, 0f, 0f));
        Texture = ImageTexture.CreateFromImage(_image);
    }

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    /// <summary>Which part of the world the texture covers (a square centred on the origin).</summary>
    public void Configure(float halfExtent) => HalfExtent = halfExtent;

    /// <summary>
    /// Ragged splat: a cluster of random blocky texels around <paramref name="position"/>, denser at the centre.
    /// Good for blood. <paramref name="strength"/> 0..1 is how much each texel gains.
    /// </summary>
    public void Splat(Vector3 position, float radius, Channel channel, float strength)
    {
        if (!ToTexel(position, out int cx, out int cy)) return;
        int r = Mathf.Max(1, Mathf.CeilToInt(radius / TexelSize));
        int drops = 1 + r * r;
        Add(cx, cy, channel, strength);
        for (int i = 0; i < drops; i++)
        {
            float a = (float)GD.RandRange(0.0, Mathf.Tau);
            float d = Mathf.Sqrt(GD.Randf()) * r;
            Add(cx + Mathf.RoundToInt(Mathf.Cos(a) * d), cy + Mathf.RoundToInt(Mathf.Sin(a) * d), channel,
                strength * (1f - 0.6f * d / r));
        }
    }

    /// <summary>Filled disc with a ragged edge. Good for scorch marks.</summary>
    public void Stamp(Vector3 position, float radius, Channel channel, float strength)
    {
        if (!ToTexel(position, out int cx, out int cy)) return;
        int r = Mathf.Max(1, Mathf.CeilToInt(radius / TexelSize));
        for (int y = -r; y <= r; y++)
        for (int x = -r; x <= r; x++)
        {
            float d = Mathf.Sqrt(x * x + y * y) / r;
            if (d > 1f + (float)GD.RandRange(-0.25, 0.1)) continue; // ragged rim
            Add(cx + x, cy + y, channel, strength * Mathf.Clamp(1.25f - d, 0f, 1f));
        }
    }

    private float TexelSize => HalfExtent * 2f / Resolution;

    private bool ToTexel(Vector3 p, out int x, out int y)
    {
        x = (int)((p.X / (HalfExtent * 2f) + 0.5f) * Resolution);
        y = (int)((p.Z / (HalfExtent * 2f) + 0.5f) * Resolution);
        return x >= 0 && y >= 0 && x < Resolution && y < Resolution;
    }

    private void Add(int x, int y, Channel channel, float amount)
    {
        if (x < 0 || y < 0 || x >= Resolution || y >= Resolution || amount <= 0f) return;
        Color c = _image.GetPixel(x, y);
        if (channel == Channel.Blood) c.R = Mathf.Min(1f, c.R + amount);
        else c.G = Mathf.Min(1f, c.G + amount);
        _image.SetPixel(x, y, c);
        _dirty = true;
    }

    public override void _Process(double delta)
    {
        _uploadTimer -= (float)delta;
        if (!_dirty || _uploadTimer > 0f) return;
        _uploadTimer = 1f / UploadsPerSecond;
        _dirty = false;
        Texture.Update(_image);
    }
}
