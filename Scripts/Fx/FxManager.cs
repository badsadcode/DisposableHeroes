using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Fx;

/// <summary>
/// One place for short-lived combat effects. Everything is pooled and shares materials:
/// no per-shot allocations, no per-particle materials (the old project's stutter source).
/// One instance per mission; reachable through <see cref="Current"/>.
/// </summary>
public partial class FxManager : Node3D
{
    public static FxManager? Current { get; private set; }

    private const int TracerPoolSize = 96;
    private const int FlashPoolSize = 12;
    private const float TracerLife = 0.13f;
    private const float TracerThickness = 0.06f;
    private const float FlashLife = 0.05f;

    public PixelParticles Particles { get; private set; } = null!;
    /// <summary>Glowing cubes: embers, sparks, burning debris.</summary>
    public PixelParticles Embers { get; private set; } = null!;
    public GroundPaint Paint { get; private set; } = null!;
    /// <summary>Blood on walls behind whoever gets hit.</summary>
    public WallSplatter Splatter { get; private set; } = null!;

    private sealed class TracerSlot
    {
        public MeshInstance3D Mesh = null!;
        public Vector3 From, To;
        public float Age = 1f;
    }

    private sealed class FlashSlot
    {
        public OmniLight3D Light = null!;
        public MeshInstance3D Mesh = null!;
        public float Age = 1f;
    }

    private readonly List<TracerSlot> _tracers = new();
    private readonly List<FlashSlot> _flashes = new();
    private int _nextTracer, _nextFlash;
    private StandardMaterial3D _squadTracerMat = null!, _juntaTracerMat = null!;
    private MeshInstance3D _marker = null!;
    private StandardMaterial3D _markerMat = null!;
    private Tween? _markerTween;

    public override void _EnterTree() => Current = this;

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    public override void _Ready()
    {
        Paint = new GroundPaint { Name = "GroundPaint" };
        AddChild(Paint);

        Particles = new PixelParticles { Name = "PixelParticles" };
        AddChild(Particles);
        Particles.PaintSettled += (pos, size) => Paint.Splat(pos, size * 1.5f, GroundPaint.Channel.Blood, 0.75f);

        Embers = new PixelParticles { Name = "Embers", Emissive = true, Capacity = 800 };
        AddChild(Embers);

        Splatter = new WallSplatter { Name = "WallSplatter" };
        AddChild(Splatter);

        _squadTracerMat = Emissive(new Color(1f, 0.86f, 0.4f), 4f);
        _juntaTracerMat = Emissive(new Color(1f, 0.28f, 0.18f), 4f);
        var box = new BoxMesh { Size = Vector3.One };
        for (int i = 0; i < TracerPoolSize; i++)
        {
            var mi = new MeshInstance3D { Mesh = box, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(mi);
            _tracers.Add(new TracerSlot { Mesh = mi });
        }

        var flashMat = Emissive(new Color(1f, 0.8f, 0.35f), 8f);
        var flashMesh = new SphereMesh { Radius = 0.14f, Height = 0.28f, RadialSegments = 8, Rings = 4 };
        for (int i = 0; i < FlashPoolSize; i++)
        {
            var light = new OmniLight3D { LightColor = new Color(1f, 0.7f, 0.3f), LightEnergy = 0f, OmniRange = 4f, Visible = false };
            var mesh = new MeshInstance3D { Mesh = flashMesh, MaterialOverride = flashMat, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(light);
            AddChild(mesh);
            _flashes.Add(new FlashSlot { Light = light, Mesh = mesh });
        }

        _markerMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = Colors.White
        };
        _marker = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.55f, OuterRadius = 0.7f, Rings = 24, RingSegments = 6 },
            MaterialOverride = _markerMat,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_marker);
    }

    private static StandardMaterial3D Emissive(Color c, float energy) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = c,
        EmissionEnabled = true,
        Emission = c,
        EmissionEnergyMultiplier = energy
    };

    // ---- Public effect API ----

    public void Tracer(Vector3 from, Vector3 to, Faction faction)
    {
        var t = _tracers[_nextTracer];
        _nextTracer = (_nextTracer + 1) % _tracers.Count;
        t.From = from;
        t.To = to;
        t.Age = 0f;
        t.Mesh.MaterialOverride = faction == Faction.Squad ? _squadTracerMat : _juntaTracerMat;
        t.Mesh.Visible = true;
        PlaceTracer(t, TracerThickness);
    }

    public void MuzzleFlash(Vector3 position)
    {
        var f = _flashes[_nextFlash];
        _nextFlash = (_nextFlash + 1) % _flashes.Count;
        f.Age = 0f;
        f.Light.GlobalPosition = position;
        f.Mesh.GlobalPosition = position;
        f.Light.LightEnergy = 2.5f;
        f.Light.Visible = true;
        f.Mesh.Visible = true;
    }

    /// <summary>Bullet hitting the world: a small puff of dirt-coloured cubes.</summary>
    public void ImpactDust(Vector3 point, Vector3 normal)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector3 v = (normal + RandomVector() * 0.8f).Normalized() * (float)GD.RandRange(2.0, 5.0);
            Color c = new Color(0.45f, 0.40f, 0.30f).Lerp(new Color(0.65f, 0.6f, 0.5f), GD.Randf());
            Particles.Emit(point + normal * 0.05f, v, (float)GD.RandRange(0.05, 0.1), (float)GD.RandRange(0.5, 1.0), c);
        }
    }

    /// <summary>A hit on flesh. Intensity 1 = ordinary hit, ~2.5 = kill shot, higher = explosive.</summary>
    public void BloodBurst(Vector3 point, Vector3 direction, float intensity = 1f)
    {
        int count = (int)(10 * intensity);
        Vector3 dir = direction.LengthSquared() > 0.001f ? direction.Normalized() : Vector3.Up;
        for (int i = 0; i < count; i++)
        {
            // Most blood sprays out the far side along the bullet's path, some back toward the shooter.
            Vector3 baseDir = GD.Randf() < 0.75f ? dir : -dir * 0.5f;
            Vector3 v = (baseDir + Vector3.Up * 0.6f + RandomVector() * 0.7f).Normalized()
                        * (float)GD.RandRange(2.5, 7.5) * Mathf.Sqrt(intensity);
            Color c = new Color(0.55f, 0.02f, 0.03f).Lerp(new Color(0.85f, 0.06f, 0.05f), GD.Randf());
            Particles.Emit(point, v, (float)GD.RandRange(0.07, 0.16), (float)GD.RandRange(6.0, 12.0), c, paint: true);
        }
    }

    /// <summary>Ground ring that shrinks and fades: confirms a move or attack order.</summary>
    public void OrderMarker(Vector3 position, Color color)
    {
        _markerTween?.Kill();
        _marker.GlobalPosition = position + Vector3.Up * 0.08f;
        _marker.Scale = Vector3.One * 1.4f;
        _markerMat.AlbedoColor = color;
        _marker.Visible = true;
        _markerTween = CreateTween().SetParallel(true);
        _markerTween.TweenProperty(_marker, "scale", Vector3.One * 0.4f, 0.45f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _markerTween.TweenProperty(_markerMat, "albedo_color:a", 0f, 0.45f);
        _markerTween.Chain().TweenCallback(Callable.From(() => _marker.Visible = false));
    }

    // ---- Per-frame pool updates ----

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        foreach (var t in _tracers)
        {
            if (!t.Mesh.Visible) continue;
            t.Age += dt;
            if (t.Age >= TracerLife) { t.Mesh.Visible = false; continue; }
            PlaceTracer(t, TracerThickness * (1f - t.Age / TracerLife));
        }

        foreach (var f in _flashes)
        {
            if (!f.Mesh.Visible) continue;
            f.Age += dt;
            if (f.Age >= FlashLife)
            {
                f.Mesh.Visible = false;
                f.Light.Visible = false;
            }
        }
    }

    private static void PlaceTracer(TracerSlot t, float thickness)
    {
        Vector3 d = t.To - t.From;
        float len = d.Length();
        if (len < 0.01f) { t.Mesh.Visible = false; return; }
        Vector3 dir = d / len;
        Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
        Basis b = Basis.LookingAt(dir, up);
        t.Mesh.GlobalTransform = new Transform3D(new Basis(b.X * thickness, b.Y * thickness, b.Z * len), t.From + d * 0.5f);
    }

    private static Vector3 RandomVector() =>
        new((float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0));
}
