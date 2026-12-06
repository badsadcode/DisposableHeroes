using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Fx;
using DisposableHeroes.Levels;

namespace DisposableHeroes.World;

/// <summary>
/// A plank wall that comes apart. Bullets barely scratch it (10%), explosives tear it down. When it goes:
/// the collider vanishes, physics plank chunks tumble out away from the blast, splinters and dust fly, and the
/// level re-bakes the navmesh and regenerates cover so soldiers walk through the hole and stop hiding behind
/// a wall that isn't there. Chunks settle and freeze after a few seconds (they stay as debris all mission).
/// </summary>
public partial class DestructibleWall : StaticBody3D, IDamageable
{
    private const float BulletFactor = 0.1f;
    private const int MaxLiveChunks = 80;
    private const float FreezeAfter = 5f;

    private static readonly Queue<RigidBody3D> LiveChunks = new();

    public Faction Faction => Faction.Neutral;
    public bool IsAlive => _health > 0f;

    private float _health;
    private Vector3 _size;
    private Material _material = null!;

    public static DestructibleWall Create(Vector3 basePos, Vector3 size, Material material, float health = 220f)
    {
        var w = new DestructibleWall
        {
            Name = "Wall",
            Position = basePos + new Vector3(0f, size.Y * 0.5f, 0f),
            CollisionLayer = PhysicsLayers.Destructibles,
            CollisionMask = 0,
            _health = health,
            _size = size,
            _material = material
        };
        w.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        w.AddChild(new MeshInstance3D { Name = "Mesh", Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        w.AddToGroup(CoverSystem.CoverGroup);
        return w;
    }

    public void ApplyDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        _health -= info.Kind == DamageKind.Explosive ? info.Amount : info.Amount * BulletFactor;
        Splinters(info.Point, info.Kind == DamageKind.Explosive ? 10 : 2);
        if (_health <= 0f) Collapse(info.Direction);
    }

    private void Collapse(Vector3 blastDir)
    {
        CollisionLayer = 0;
        RemoveFromGroup(CoverSystem.CoverGroup);
        GetNode<Node3D>("Mesh").Visible = false;

        Vector3 push = new(blastDir.X, 0f, blastDir.Z);
        push = push.LengthSquared() > 0.01f ? push.Normalized() : Vector3.Forward;
        SpawnChunks(push);
        Splinters(GlobalPosition, 30);
        Core.Sfx.Play3D(Core.SfxId.Impact, GlobalPosition, 6f);
        Core.CombatStats.WallsDestroyed++;

        Level.Current?.RequestNavigationRebake();
    }

    /// <summary>Splits the wall along its long axis into plank-sized physics chunks.</summary>
    private void SpawnChunks(Vector3 push)
    {
        bool alongX = _size.X >= _size.Z;
        float length = alongX ? _size.X : _size.Z;
        int columns = Mathf.Clamp((int)(length / 0.9f), 1, 8);
        int rows = 2;
        Vector3 chunkSize = alongX
            ? new Vector3(length / columns, _size.Y / rows, _size.Z)
            : new Vector3(_size.X, _size.Y / rows, length / columns);

        var parent = GetParent<Node3D>().GetParent<Node3D>(); // outside the navigation region: debris is never baked
        for (int c = 0; c < columns; c++)
        for (int r = 0; r < rows; r++)
        {
            float along = -length * 0.5f + (c + 0.5f) * length / columns;
            float up = -_size.Y * 0.5f + (r + 0.5f) * _size.Y / rows;
            Vector3 local = alongX ? new Vector3(along, up, 0f) : new Vector3(0f, up, along);

            var chunk = new RigidBody3D
            {
                CollisionLayer = 0,
                CollisionMask = PhysicsLayers.World,
                Mass = 8f,
                PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0.1f }
            };
            chunk.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = chunkSize * 0.95f } });
            chunk.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = chunkSize * 0.95f }, MaterialOverride = _material });
            parent.AddChild(chunk);
            chunk.GlobalTransform = new Transform3D(GlobalTransform.Basis, GlobalTransform * local);
            chunk.LinearVelocity = push * (float)GD.RandRange(3.0, 7.0) + Vector3.Up * (float)GD.RandRange(2.0, 5.0)
                                   + new Vector3((float)GD.RandRange(-1.5, 1.5), 0f, (float)GD.RandRange(-1.5, 1.5));
            chunk.AngularVelocity = new Vector3((float)GD.RandRange(-6.0, 6.0), (float)GD.RandRange(-4.0, 4.0), (float)GD.RandRange(-6.0, 6.0));
            Track(chunk);
        }
    }

    /// <summary>Keeps the physics budget bounded: chunks freeze once settled, the oldest freeze early under load.</summary>
    private void Track(RigidBody3D chunk)
    {
        LiveChunks.Enqueue(chunk);
        while (LiveChunks.Count > MaxLiveChunks)
        {
            var old = LiveChunks.Dequeue();
            if (IsInstanceValid(old)) old.Freeze = true;
        }
        GetTree().CreateTimer(FreezeAfter).Timeout += () =>
        {
            if (IsInstanceValid(chunk)) chunk.Freeze = true;
        };
    }

    private static void Splinters(Vector3 at, int count)
    {
        var particles = FxManager.Current?.Particles;
        if (particles == null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 v = new((float)GD.RandRange(-3.0, 3.0), (float)GD.RandRange(1.0, 5.0), (float)GD.RandRange(-3.0, 3.0));
            Color c = new Color(0.45f, 0.32f, 0.18f).Lerp(new Color(0.7f, 0.55f, 0.35f), GD.Randf());
            particles.Emit(at, v, (float)GD.RandRange(0.06, 0.14), (float)GD.RandRange(4.0, 8.0), c);
        }
    }
}
