using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.World;

namespace DisposableHeroes.Levels;

/// <summary>
/// Milestone 1 test ground, generated in code: a flat 100x100 m field with rock clusters, a walled
/// village, sandbag outposts and patches of jungle foliage that cut sightlines.
/// THROWAWAY: real levels will be authored scenes using the same markers (see Level).
/// Layout: squad lands in the south (+Z), enemies hold the village and outposts to the north (-Z).
/// </summary>
public partial class GreyboxLevel : Level
{
    private Node3D _nav = null!;
    private Node3D _foliage = null!;
    private StandardMaterial3D _rock = null!, _wall = null!, _sandbag = null!;
    private readonly RandomNumberGenerator _rng = new() { Seed = 7 };

    protected override void BuildContent()
    {
        BuildLighting();

        _nav = new NavigationRegion3D { Name = "Navigation" };
        AddChild(_nav);

        _rock = Mat(new Color(0.42f, 0.42f, 0.40f));
        _wall = new StandardMaterial3D
        {
            AlbedoTexture = GD.Load<Texture2D>("res://Assets/Textures/Structures/timber_planks_albedo.png"),
            Uv1Triplanar = true,
            Uv1Scale = new Vector3(0.45f, 0.45f, 0.45f),
            Roughness = 0.9f
        };
        _sandbag = Mat(new Color(0.55f, 0.50f, 0.34f));

        _foliage = new Node3D { Name = "Foliage" }; // NOT under Navigation: bushes never block movement
        AddChild(_foliage);

        BuildGround();

        // Village in the middle: two huts with doorways.
        Hut(new Vector3(-6f, 0f, -2f), 6f, 5f, doorSouth: true);
        Hut(new Vector3(8f, 0f, 3f), 5f, 5f, doorSouth: false);

        // A broken wall line across the map, with gaps to funnel through.
        Block(new Vector3(-24f, 0f, 16f), new Vector3(16f, 2.2f, 0.6f));
        Block(new Vector3(0f, 0f, 16f), new Vector3(14f, 2.2f, 0.6f));
        Block(new Vector3(23f, 0f, 16f), new Vector3(12f, 2.2f, 0.6f));

        // Sandbag outposts (low cover: block movement, not sight).
        SandbagArc(new Vector3(18f, 0f, -18f));
        SandbagArc(new Vector3(-22f, 0f, -14f));
        SandbagArc(new Vector3(0f, 0f, -33f));

        // Rock clusters.
        Rock(new Vector3(-12f, 0f, 28f), 2.5f, 15f);
        Rock(new Vector3(-10f, 0f, 30f), 1.6f, 40f);
        Rock(new Vector3(14f, 0f, 26f), 3f, -10f);
        Rock(new Vector3(30f, 0f, 2f), 2.8f, 25f);
        Rock(new Vector3(-32f, 0f, 4f), 3.2f, 5f);
        Rock(new Vector3(-3f, 0f, 9f), 1.4f, 60f);

        // Dense jungle patches: hide in them, get ambushed from them, shoot them to pieces.
        JunglePatch(new Vector3(-18f, 0f, 6f), 7f, 14);
        JunglePatch(new Vector3(20f, 0f, 9f), 6f, 12);
        JunglePatch(new Vector3(-30f, 0f, -24f), 9f, 18);
        JunglePatch(new Vector3(32f, 0f, -22f), 8f, 16);
        JunglePatch(new Vector3(7f, 0f, -21f), 5f, 9);
        JunglePatch(new Vector3(-36f, 0f, 30f), 8f, 14);
        JunglePatch(new Vector3(36f, 0f, 32f), 8f, 14);
        JunglePatch(new Vector3(-8f, 0f, -14f), 5f, 8);
        JunglePatch(new Vector3(24f, 0f, -36f), 7f, 12);
        JunglePatch(new Vector3(-24f, 0f, 24f), 6f, 10);
        JunglePatch(new Vector3(10f, 0f, 30f), 5f, 8);
        // Fuel drums by the enemy positions: shoot them, or throw a grenade, and watch the chain.
        foreach (var b in new[] { new Vector3(-1f, 0f, -4.5f), new Vector3(0.2f, 0f, -5.2f), new Vector3(15.5f, 0f, -21.5f),
                                  new Vector3(16.3f, 0f, -22f), new Vector3(-24.5f, 0f, -17f), new Vector3(3.5f, 0f, -36.5f) })
            _nav.AddChild(ExplosiveBarrel.Create(b));

        ScatterBushes(70);
        JungleDressing.Grass(this, HalfExtent + 15f, 9000, _rng);
        PlantPalms(30);

        BuildMarkers();
    }

    private void BuildLighting() =>
        AddChild(new LightingRig { Name = "Lighting", Preset = LightingRig.TimeOfDay.Morning });

    private void BuildGround()
    {
        float size = HalfExtent * 2f;
        var body = new StaticBody3D { Name = "Ground", CollisionLayer = PhysicsLayers.World };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(size, 1f, size) }, Position = new Vector3(0f, -0.5f, 0f) });
        _nav.AddChild(body);

        // The visible ground runs well past the playable square so the map edge disappears into the haze.
        AddChild(new MeshInstance3D
        {
            Name = "GroundMesh",
            Mesh = new PlaneMesh { Size = new Vector2(size * 3f, size * 3f) },
            MaterialOverride = GroundMaterial.Create(HalfExtent)
        });

        // Invisible boundary walls so nobody leaves the map.
        float h = HalfExtent;
        Block(new Vector3(0f, 0f, -h), new Vector3(size, 3f, 1f), null);
        Block(new Vector3(0f, 0f, h), new Vector3(size, 3f, 1f), null);
        Block(new Vector3(-h, 0f, 0f), new Vector3(1f, 3f, size), null);
        Block(new Vector3(h, 0f, 0f), new Vector3(1f, 3f, size), null);
    }

    private void BuildMarkers()
    {
        AddMarker(this, "SquadSpawn", new Vector3(0f, 0.1f, 40f));
        AddMarker(this, "DevAdvanceTarget", new Vector3(-2f, 0.1f, 6f));

        var spawns = new Node3D { Name = "EnemySpawns" };
        AddChild(spawns);

        // Village garrison: walks between the huts.
        Enemy(spawns, new Vector3(-2f, 0.1f, 2f), new Vector3(2f, 0.1f, -6f), new Vector3(-10f, 0.1f, 6f));
        Enemy(spawns, new Vector3(3f, 0.1f, 6f), new Vector3(12f, 0.1f, 8f), new Vector3(2f, 0.1f, -2f));
        Enemy(spawns, new Vector3(-7f, 0.1f, -2f)); // inside the west hut

        // East outpost.
        Enemy(spawns, new Vector3(18f, 0.1f, -20f));
        Enemy(spawns, new Vector3(20f, 0.1f, -17f), new Vector3(26f, 0.1f, -6f));

        // West outpost.
        Enemy(spawns, new Vector3(-22f, 0.1f, -16f));
        Enemy(spawns, new Vector3(-20f, 0.1f, -12f), new Vector3(-14f, 0.1f, -2f));

        // North position.
        Enemy(spawns, new Vector3(-2f, 0.1f, -35f));
        Enemy(spawns, new Vector3(2f, 0.1f, -35f));
        Enemy(spawns, new Vector3(0f, 0.1f, -30f), new Vector3(10f, 0.1f, -28f), new Vector3(-10f, 0.1f, -28f));
    }

    // ---- Building helpers ----

    private static StandardMaterial3D Mat(Color c) => new() { AlbedoColor = c, Roughness = 0.9f };

    /// <summary>A static box standing on the ground at <paramref name="basePos"/>. Null material = invisible.</summary>
    private void Block(Vector3 basePos, Vector3 size, StandardMaterial3D? mat, float yawDeg = 0f) =>
        Block(basePos, size, mat == null ? null : () => new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat }, yawDeg);

    /// <summary>A static box collider standing on the ground with any visual. Null visual = invisible, no cover.</summary>
    private void Block(Vector3 basePos, Vector3 size, System.Func<Node3D>? visual, float yawDeg)
    {
        var body = new StaticBody3D
        {
            CollisionLayer = PhysicsLayers.World,
            Position = basePos + new Vector3(0f, size.Y * 0.5f, 0f),
            RotationDegrees = new Vector3(0f, yawDeg, 0f)
        };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        if (visual != null)
        {
            body.AddChild(visual());
            body.AddToGroup(CoverSystem.CoverGroup); // visible solid obstacles give cover
        }
        _nav.AddChild(body);
    }

    private void Block(Vector3 basePos, Vector3 size) => Block(basePos, size, _wall);

    private void Rock(Vector3 pos, float size, float yaw)
    {
        var dims = new Vector3(size, size * 0.8f, size * 1.2f);
        Block(pos, dims, () => JungleDressing.RockVisual(dims), yaw);
    }

    /// <summary>Palms along the jungle patches and map edges, kept off the landing zone and out of the village.</summary>
    private void PlantPalms(int count)
    {
        Vector3 landing = new(0f, 0f, 40f);
        for (int placed = 0, tries = 0; placed < count && tries < count * 20; tries++)
        {
            var p = new Vector3(_rng.RandfRange(-HalfExtent + 2f, HalfExtent - 2f), 0f, _rng.RandfRange(-HalfExtent + 2f, HalfExtent - 2f));
            if (p.DistanceTo(landing) < 10f) continue;
            if (Mathf.Abs(p.X) < 16f && p.Z > -10f && p.Z < 12f) continue;   // village
            if (Mathf.Abs(p.Z - 16f) < 2.5f) continue;                        // the long wall
            JungleDressing.Palm(_nav, p, _rng);
            placed++;
        }
    }

    /// <summary>A cluster of foliage clumps around <paramref name="center"/>.</summary>
    private void JunglePatch(Vector3 center, float radius, int clumps)
    {
        for (int i = 0; i < clumps; i++)
        {
            float a = _rng.RandfRange(0f, Mathf.Tau);
            float d = Mathf.Sqrt(_rng.Randf()) * radius;
            AddClump(center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), _rng.RandfRange(0.9f, 1.6f));
        }
    }

    /// <summary>Lone bushes across the map, kept off the landing zone.</summary>
    private void ScatterBushes(int count)
    {
        Vector3 landing = new(0f, 0f, 40f);
        for (int placed = 0, tries = 0; placed < count && tries < count * 10; tries++)
        {
            var p = new Vector3(_rng.RandfRange(-HalfExtent + 3f, HalfExtent - 3f), 0f, _rng.RandfRange(-HalfExtent + 3f, HalfExtent - 3f));
            if (p.DistanceTo(landing) < 9f) continue;
            AddClump(p, _rng.RandfRange(0.7f, 1.2f));
            placed++;
        }
    }

    private void AddClump(Vector3 pos, float radius) =>
        _foliage.AddChild(FoliageClump.Create(pos, radius, _rng.RandfRange(1.7f, 2.4f), _rng));

    /// <summary>A plank hut with a doorway. Its walls are destructible (grenades and barrels tear them down).</summary>
    private void Hut(Vector3 center, float width, float depth, bool doorSouth)
    {
        const float h = 2.6f, t = 0.3f, door = 1.8f;
        float hw = width * 0.5f, hd = depth * 0.5f;
        HutWall(center + new Vector3(-hw, 0f, 0f), new Vector3(t, h, depth));
        HutWall(center + new Vector3(hw, 0f, 0f), new Vector3(t, h, depth));

        float doorZ = doorSouth ? hd : -hd;
        float solidZ = doorSouth ? -hd : hd;
        HutWall(center + new Vector3(0f, 0f, solidZ), new Vector3(width, h, t));
        float side = (width - door) * 0.5f;
        HutWall(center + new Vector3(-hw + side * 0.5f, 0f, doorZ), new Vector3(side, h, t));
        HutWall(center + new Vector3(hw - side * 0.5f, 0f, doorZ), new Vector3(side, h, t));
    }

    private void HutWall(Vector3 basePos, Vector3 size) => _nav.AddChild(DestructibleWall.Create(basePos, size, _wall));

    private void SandbagArc(Vector3 center)
    {
        // Open side faces north (away from the squad's approach).
        Block(center + new Vector3(0f, 0f, 2.5f), new Vector3(5f, 0.9f, 0.8f), _sandbag);
        Block(center + new Vector3(-2.8f, 0f, 1f), new Vector3(0.8f, 0.9f, 3f), _sandbag, 20f);
        Block(center + new Vector3(2.8f, 0f, 1f), new Vector3(0.8f, 0.9f, 3f), _sandbag, -20f);
    }

    private static Marker3D AddMarker(Node parent, string name, Vector3 pos)
    {
        var m = new Marker3D { Name = name, Position = pos };
        parent.AddChild(m);
        return m;
    }

    private static void Enemy(Node3D parent, Vector3 pos, params Vector3[] patrol)
    {
        var m = new Marker3D { Position = pos };
        parent.AddChild(m);
        foreach (var p in patrol)
            m.AddChild(new Marker3D { Position = p - pos });
    }
}
