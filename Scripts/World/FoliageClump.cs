using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;

namespace DisposableHeroes.World;

/// <summary>
/// A clump of jungle vegetation. Blocks sight (see Perception), never blocks movement,
/// soaks some bullets and lets others through, and gets shredded by gunfire until a stump is left
/// and the sightline is open. Greybox look: a few leafy blobs. The real jungle arrives in Milestone 3.
/// </summary>
public partial class FoliageClump : StaticBody3D, IDamageable
{
    /// <summary>Chance a bullet passes through instead of stopping in the leaves.</summary>
    public const float BulletPenetration = 0.5f;

    private static readonly Color LeafDark = new(0.10f, 0.24f, 0.08f);
    private static readonly Color LeafLight = new(0.24f, 0.42f, 0.12f);
    private static StandardMaterial3D[]? _leafMats;
    private static StandardMaterial3D? _stumpMat;

    public Faction Faction => Faction.Neutral;
    public bool IsAlive => _health > 0f;
    public float Radius { get; private set; }

    private float _health;
    private float _maxHealth;
    private Node3D _leaves = null!;

    /// <summary>Builds a clump standing on the ground at <paramref name="position"/>.</summary>
    public static FoliageClump Create(Vector3 position, float radius, float height, RandomNumberGenerator rng)
    {
        var clump = new FoliageClump
        {
            Position = position,
            Radius = radius,
            CollisionLayer = PhysicsLayers.Foliage,
            CollisionMask = 0
        };
        clump._maxHealth = 40f + radius * 50f;
        clump._health = clump._maxHealth;

        clump.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = radius, Height = height },
            Position = new Vector3(0f, height * 0.5f, 0f)
        });

        clump._leaves = new Node3D { Name = "Leaves" };
        clump.AddChild(clump._leaves);
        var mats = LeafMaterials();
        int blobs = 3 + (int)(radius * 3f);
        for (int i = 0; i < blobs; i++)
        {
            float a = rng.RandfRange(0f, Mathf.Tau);
            float d = rng.RandfRange(0f, radius * 0.55f);
            float r = rng.RandfRange(radius * 0.45f, radius * 0.75f);
            float y = rng.RandfRange(height * 0.3f, height - r * 0.6f);
            clump._leaves.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = r, Height = r * 1.7f, RadialSegments = 8, Rings = 5 },
                MaterialOverride = mats[rng.RandiRange(0, mats.Length - 1)],
                Position = new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d),
                Rotation = new Vector3(0f, a, 0f)
            });
        }
        return clump;
    }

    public void ApplyDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        float amount = info.Kind == DamageKind.Explosive ? info.Amount * 3f : info.Amount;
        _health -= amount;

        LeafBurst(info.Point, info.Kind == DamageKind.Explosive ? 18 : 4);
        if (GD.Randf() < 0.3f) Sfx.Play3D(SfxId.Rustle, info.Point, -8f);

        if (_health <= 0f)
        {
            Shred();
            return;
        }

        // Thin out visibly as it takes damage.
        float f = 0.45f + 0.55f * (_health / _maxHealth);
        _leaves.Scale = new Vector3(f, Mathf.Lerp(0.6f, 1f, f), f);
    }

    private void Shred()
    {
        CollisionLayer = 0; // no longer blocks sight or bullets
        CombatStats.FoliageShredded++;
        LeafBurst(GlobalPosition + Vector3.Up * 1f, 30);
        Sfx.Play3D(SfxId.Rustle, GlobalPosition + Vector3.Up, -2f);
        _leaves.QueueFree();
        _stumpMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.2f, 0.12f), Roughness = 1f };
        AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = Radius * 0.35f, BottomRadius = Radius * 0.5f, Height = 0.35f, RadialSegments = 7 },
            MaterialOverride = _stumpMat,
            Position = new Vector3(0f, 0.17f, 0f)
        });
    }

    private void LeafBurst(Vector3 point, int count)
    {
        var particles = FxManager.Current?.Particles;
        if (particles == null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 v = new((float)GD.RandRange(-2.5, 2.5), (float)GD.RandRange(1.0, 4.0), (float)GD.RandRange(-2.5, 2.5));
            Color c = LeafDark.Lerp(LeafLight, GD.Randf());
            particles.Emit(point, v, (float)GD.RandRange(0.06, 0.12), (float)GD.RandRange(4.0, 8.0), c);
        }
    }

    private static StandardMaterial3D[] LeafMaterials()
    {
        if (_leafMats != null) return _leafMats;
        _leafMats = new StandardMaterial3D[4];
        for (int i = 0; i < _leafMats.Length; i++)
        {
            _leafMats[i] = new StandardMaterial3D
            {
                AlbedoColor = LeafDark.Lerp(LeafLight, i / 3f),
                Roughness = 0.85f
            };
        }
        return _leafMats;
    }
}
