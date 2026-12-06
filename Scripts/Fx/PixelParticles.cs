using System;
using Godot;

namespace DisposableHeroes.Fx;

/// <summary>
/// Blocky "pixel" cube particles: blood, dust, sparks. Thousands of them in ONE draw call.
/// Simulated on the CPU, rendered through a single MultiMesh whose buffer is rewritten every frame.
/// Cubes fly, bounce once or twice, then settle flat on the ground until their lifetime runs out.
/// (Milestone 3 paints settled blood into the terrain instead of keeping the cubes around.)
/// </summary>
public partial class PixelParticles : MultiMeshInstance3D
{
    private const int Stride = 16; // 12 floats transform (3x4, row-major) + 4 floats colour
    private const float Gravity = 22f;
    private const float FadeTime = 0.6f;

    [Export] public int Capacity { get; set; } = 3000;

    /// <summary>Ground height under a point. Flat by default; the level can supply a real one.</summary>
    public Func<Vector3, float> GroundHeight { get; set; } = _ => 0f;

    /// <summary>Raised when a particle that was emitted with paint=true comes to rest: (position, size).</summary>
    public event Action<Vector3, float>? PaintSettled;

    /// <summary>Unshaded and glowing (embers, sparks): colours above 1 bloom. Set before adding to the tree.</summary>
    [Export] public bool Emissive { get; set; }

    /// <summary>Seconds a painting particle stays visible after landing: the stain it left takes over.</summary>
    private const float PaintedLinger = 1.2f;

    private struct Particle
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Color Color;
        public float Size;
        public float Age;
        public float Life;
        public bool Alive;
        public bool Settled;
        public bool Paints;
    }

    private Particle[] _particles = Array.Empty<Particle>();
    private float[] _buffer = Array.Empty<float>();
    private int _next;

    public override void _Ready()
    {
        _particles = new Particle[Capacity];
        _buffer = new float[Capacity * Stride];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = Vector3.One }
        };
        mm.InstanceCount = Capacity;
        Multimesh = mm;

        MaterialOverride = Emissive
            ? new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }
            : new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.45f };
        CastShadow = ShadowCastingSetting.Off;
        // Particles fly everywhere; never let the whole batch get frustum-culled.
        CustomAabb = new Aabb(new Vector3(-500f, -50f, -500f), new Vector3(1000f, 200f, 1000f));
    }

    /// <summary>
    /// Spawns one cube. Oldest particles are recycled when the pool is full.
    /// <paramref name="paint"/>: when it lands it raises PaintSettled (blood soaks into the ground) and fades soon after.
    /// </summary>
    public void Emit(Vector3 position, Vector3 velocity, float size, float life, Color color, bool paint = false)
    {
        _particles[_next] = new Particle
        {
            Position = position,
            Velocity = velocity,
            Size = size,
            Life = life,
            Color = color,
            Alive = true,
            Paints = paint
        };
        _next = (_next + 1) % Capacity;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        for (int i = 0; i < _particles.Length; i++)
        {
            ref Particle p = ref _particles[i];
            int o = i * Stride;

            if (p.Alive)
            {
                p.Age += dt;
                if (p.Age >= p.Life) p.Alive = false;
            }

            if (!p.Alive)
            {
                _buffer[o] = 0f; _buffer[o + 5] = 0f; _buffer[o + 10] = 0f; // zero scale = invisible
                continue;
            }

            if (!p.Settled) Simulate(ref p, dt);

            float s = p.Size;
            float remaining = p.Life - p.Age;
            if (remaining < FadeTime) s *= remaining / FadeTime;
            float sy = p.Settled ? s * 0.3f : s; // settled cubes flatten into splats

            _buffer[o + 0] = s;  _buffer[o + 1] = 0f; _buffer[o + 2] = 0f;  _buffer[o + 3] = p.Position.X;
            _buffer[o + 4] = 0f; _buffer[o + 5] = sy; _buffer[o + 6] = 0f;  _buffer[o + 7] = p.Position.Y;
            _buffer[o + 8] = 0f; _buffer[o + 9] = 0f; _buffer[o + 10] = s;  _buffer[o + 11] = p.Position.Z;
            _buffer[o + 12] = p.Color.R; _buffer[o + 13] = p.Color.G; _buffer[o + 14] = p.Color.B; _buffer[o + 15] = p.Color.A;
        }

        RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _buffer);
    }

    private void Simulate(ref Particle p, float dt)
    {
        p.Velocity.Y -= Gravity * dt;
        p.Position += p.Velocity * dt;

        float floor = GroundHeight(p.Position) + p.Size * 0.15f;
        if (p.Position.Y > floor) return;

        p.Position.Y = floor;
        if (p.Velocity.Y < -4f)
        {
            p.Velocity = new Vector3(p.Velocity.X * 0.45f, -p.Velocity.Y * 0.25f, p.Velocity.Z * 0.45f);
        }
        else
        {
            p.Velocity = Vector3.Zero;
            p.Settled = true;
            if (p.Paints)
            {
                PaintSettled?.Invoke(p.Position, p.Size);
                p.Life = Mathf.Min(p.Life, p.Age + PaintedLinger);
            }
        }
    }
}
