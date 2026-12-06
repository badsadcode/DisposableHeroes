using Godot;
using DisposableHeroes.Core;

namespace DisposableHeroes.Combat;

/// <summary>
/// A thrown hand grenade: flies a ballistic arc, bounces and rolls off walls and ground, and goes off
/// <see cref="FuseAfterLanding"/> seconds after it first hits something (or <see cref="MaxFuse"/> after the throw).
/// The arc maths is shared with the aiming preview (<see cref="LaunchVelocity"/>, <see cref="PointOnArc"/>), so
/// what you see is where it goes, until it bounces off something.
/// </summary>
public partial class Grenade : Node3D
{
    public const float Gravity = 20f;
    public const float MaxRange = 20f;
    private const float FuseAfterLanding = 0.75f;
    private const float MaxFuse = 3f;
    private const float Bounciness = 0.35f;

    private static StandardMaterial3D? _mat;

    public Vector3 Velocity { get; set; }
    public Node? Thrower { get; set; }
    public ExplosionSpec Spec { get; set; } = Explosions.Grenade;

    private float _age;
    private float _fuse = MaxFuse;
    private bool _landed;
    private MeshInstance3D _mesh = null!;

    /// <summary>Flight time for a throw of a given length: lobs long, snaps short.</summary>
    public static float FlightTime(float distance) => Mathf.Clamp(0.5f + distance * 0.035f, 0.5f, 1.3f);

    /// <summary>The launch velocity that lands on <paramref name="target"/>.</summary>
    public static Vector3 LaunchVelocity(Vector3 from, Vector3 target)
    {
        float t = FlightTime(new Vector2(target.X - from.X, target.Z - from.Z).Length());
        return (target - from) / t + Vector3.Up * 0.5f * Gravity * t;
    }

    public static Vector3 PointOnArc(Vector3 from, Vector3 velocity, float t) =>
        from + velocity * t + Vector3.Down * 0.5f * Gravity * t * t;

    /// <summary>Keeps throws within reach: farther clicks become max-range throws in the same direction.</summary>
    public static Vector3 ClampTarget(Vector3 from, Vector3 target)
    {
        Vector3 flat = new(target.X - from.X, 0f, target.Z - from.Z);
        if (flat.Length() <= MaxRange) return target;
        Vector3 t = from + flat.Normalized() * MaxRange;
        return new Vector3(t.X, target.Y, t.Z);
    }

    public override void _Ready()
    {
        // Plain material on purpose: a one-off shader variant (e.g. emission) compiles the moment the first
        // grenade appears and freezes the game for ~140 ms.
        _mat ??= new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.26f, 0.14f), Roughness = 0.5f };
        _mesh = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = _mat
        };
        AddChild(_mesh);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        _fuse -= dt;
        if (_fuse <= 0f)
        {
            Explosions.Detonate(this, GlobalPosition, Spec, Thrower);
            QueueFree();
            return;
        }

        Velocity += Vector3.Down * Gravity * dt;
        Vector3 from = GlobalPosition;
        Vector3 to = from + Velocity * dt;

        var hit = GetWorld3D().DirectSpaceState.IntersectRay(
            PhysicsRayQueryParameters3D.Create(from, to, PhysicsLayers.World | PhysicsLayers.Destructibles));
        if (hit.Count > 0)
        {
            Vector3 normal = (Vector3)hit["normal"];
            GlobalPosition = (Vector3)hit["position"] + normal * 0.13f;
            Velocity = Velocity.Bounce(normal) * Bounciness;
            if (Velocity.Length() < 1.2f) Velocity = Vector3.Zero;
            if (!_landed)
            {
                _landed = true;
                _fuse = Mathf.Min(_fuse, FuseAfterLanding);
            }
        }
        else
        {
            GlobalPosition = to;
        }

        _mesh.Rotation += new Vector3(9f, 0f, 6f) * dt * Mathf.Min(1f, Velocity.Length());
    }
}
