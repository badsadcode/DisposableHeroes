using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Units;

namespace DisposableHeroes.Squad;

/// <summary>
/// The aiming preview while G is held: the throw arc and the blast radius on the ground. The ring turns bright
/// red when any squad soldier is inside it: friendly fire you can see coming.
/// </summary>
public partial class GrenadeAim : Node3D
{
    private const int ArcSegments = 24;

    private MeshInstance3D _arc = null!;
    private ImmediateMesh _arcMesh = null!;
    private MeshInstance3D _ring = null!;
    private StandardMaterial3D _arcMat = null!, _ringMat = null!;

    private static readonly Color Safe = new(1f, 0.65f, 0.15f, 0.85f);
    private static readonly Color Danger = new(1f, 0.1f, 0.08f, 0.95f);

    public override void _Ready()
    {
        _arcMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Safe, NoDepthTest = true };
        _ringMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Safe };
        _arcMesh = new ImmediateMesh();
        _arc = new MeshInstance3D { Mesh = _arcMesh, MaterialOverride = _arcMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.94f, OuterRadius = 1f, Rings = 48, RingSegments = 4 },
            MaterialOverride = _ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_arc);
        AddChild(_ring);
        Hide();
    }

    /// <summary>Draws the throw from <paramref name="from"/> to <paramref name="target"/>; colours it by whether squadmates are in the blast.</summary>
    public void Show(Vector3 from, Vector3 target, float blastRadius, IEnumerable<Unit> squad)
    {
        Visible = true;
        bool danger = false;
        foreach (var u in squad)
            if (u.IsAlive && u.GlobalPosition.DistanceTo(target) < blastRadius) { danger = true; break; }
        Color c = danger ? Danger : Safe;
        _arcMat.AlbedoColor = c;
        _ringMat.AlbedoColor = c;

        Vector3 v = Grenade.LaunchVelocity(from, target);
        float tEnd = Grenade.FlightTime(new Vector2(target.X - from.X, target.Z - from.Z).Length());
        _arcMesh.ClearSurfaces();
        _arcMesh.SurfaceBegin(Mesh.PrimitiveType.LineStrip);
        for (int i = 0; i <= ArcSegments; i++)
            _arcMesh.SurfaceAddVertex(Grenade.PointOnArc(from, v, tEnd * i / ArcSegments));
        _arcMesh.SurfaceEnd();

        _ring.GlobalPosition = new Vector3(target.X, target.Y + 0.08f, target.Z);
        _ring.Scale = new Vector3(blastRadius, 1f, blastRadius);
    }

    public new void Hide() => Visible = false;
}
