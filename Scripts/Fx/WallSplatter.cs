using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Fx;

/// <summary>
/// Blood sprayed onto whatever stands behind someone who gets hit: walls, rocks, barrels. Pooled Godot Decals
/// (oldest reused first) with procedurally generated blocky splat textures, so they match the pixel gore.
/// Ground blood is handled by GroundPaint; this is only for vertical and raised surfaces.
/// </summary>
public partial class WallSplatter : Node3D
{
    private const int PoolSize = 64;
    private const int Variants = 4;
    private const float Reach = 2.5f;

    private readonly List<Decal> _pool = new();
    private readonly ImageTexture[] _textures = new ImageTexture[Variants];
    private int _next;

    public override void _Ready()
    {
        for (int i = 0; i < Variants; i++) _textures[i] = MakeSplatTexture(i);
        for (int i = 0; i < PoolSize; i++)
        {
            var d = new Decal { Visible = false, UpperFade = 0.05f, LowerFade = 0.05f, NormalFade = 0.4f };
            AddChild(d);
            _pool.Add(d);
        }
    }

    public override void _ExitTree()
    {
        foreach (var d in _pool) d.TextureAlbedo = null;
        foreach (var t in _textures) t?.Dispose();
    }

    /// <summary>
    /// Traces on from a hit along the bullet's direction; if a wall is within reach, splats it.
    /// <paramref name="intensity"/> scales the size (kill shots and explosions splat bigger).
    /// </summary>
    public void Spray(Vector3 hitPoint, Vector3 direction, float intensity)
    {
        if (direction.LengthSquared() < 0.001f) return;
        Vector3 dir = direction.Normalized();
        var query = PhysicsRayQueryParameters3D.Create(hitPoint + dir * 0.3f, hitPoint + dir * Reach, PhysicsLayers.SolidSightBlockers);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0) return;

        Vector3 point = (Vector3)hit["position"];
        Vector3 normal = (Vector3)hit["normal"];
        float dist = point.DistanceTo(hitPoint);
        float size = Mathf.Lerp(1.1f, 0.5f, dist / Reach) * Mathf.Sqrt(intensity) * (float)GD.RandRange(0.8, 1.2);

        var d = _pool[_next];
        _next = (_next + 1) % _pool.Count;
        d.TextureAlbedo = _textures[GD.Randi() % Variants];
        d.Size = new Vector3(size, 0.6f, size);
        d.Modulate = new Color(1f, 1f, 1f, (float)GD.RandRange(0.8, 1.0));

        // A decal projects along its local -Y: point Y out of the surface, spin randomly around it.
        Vector3 up = normal;
        Vector3 side = Mathf.Abs(up.Dot(Vector3.Up)) > 0.9f ? Vector3.Right : Vector3.Up;
        Vector3 x = side.Cross(up).Normalized().Rotated(up, (float)GD.RandRange(0.0, Mathf.Tau));
        Vector3 z = x.Cross(up).Normalized();
        d.GlobalTransform = new Transform3D(new Basis(x, up, z), point);
        d.Visible = true;
    }

    /// <summary>A 32x32 blocky splat: a dense core of 2x2 "pixels" thinning out, plus a few flung drops.</summary>
    private static ImageTexture MakeSplatTexture(int seed)
    {
        const int n = 32;
        var rng = new RandomNumberGenerator { Seed = (ulong)(seed * 7919 + 17) };
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        img.Fill(new Color(0f, 0f, 0f, 0f));
        var dark = new Color(0.28f, 0.01f, 0.015f);
        var bright = new Color(0.55f, 0.03f, 0.03f);

        void Block(int x, int y, Color c)
        {
            for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
                if (x + dx >= 0 && y + dy >= 0 && x + dx < n && y + dy < n) img.SetPixel(x + dx, y + dy, c);
        }

        for (int i = 0; i < 70; i++)
        {
            float a = rng.RandfRange(0f, Mathf.Tau);
            float r = Mathf.Pow(rng.Randf(), 1.6f) * n * 0.36f;
            int x = (int)(n / 2 + Mathf.Cos(a) * r) & ~1;
            int y = (int)(n / 2 + Mathf.Sin(a) * r) & ~1;
            Block(x, y, dark.Lerp(bright, rng.Randf()));
        }
        for (int i = 0; i < 8; i++) // flung drops
        {
            float a = rng.RandfRange(0f, Mathf.Tau);
            float r = rng.RandfRange(n * 0.36f, n * 0.48f);
            Block((int)(n / 2 + Mathf.Cos(a) * r) & ~1, (int)(n / 2 + Mathf.Sin(a) * r) & ~1, dark);
        }

        var tex = ImageTexture.CreateFromImage(img);
        return tex;
    }
}
