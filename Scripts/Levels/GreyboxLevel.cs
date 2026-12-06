using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Levels;

/// <summary>
/// Milestone 1 test ground, generated in code: a flat 100x100 m field with rock clusters, a walled
/// village, sandbag outposts and tall "jungle" blocks that cut sightlines.
/// THROWAWAY: real levels will be authored scenes using the same markers (see Level).
/// Layout: squad lands in the south (+Z), enemies hold the village and outposts to the north (-Z).
/// </summary>
public partial class GreyboxLevel : Level
{
    private Node3D _nav = null!;
    private StandardMaterial3D _rock = null!, _wall = null!, _sandbag = null!, _jungle = null!;

    protected override void BuildContent()
    {
        BuildLighting();

        _nav = new NavigationRegion3D { Name = "Navigation" };
        AddChild(_nav);

        _rock = Mat(new Color(0.42f, 0.42f, 0.40f));
        _wall = Mat(new Color(0.62f, 0.52f, 0.38f));
        _sandbag = Mat(new Color(0.55f, 0.50f, 0.34f));
        _jungle = Mat(new Color(0.16f, 0.32f, 0.14f));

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

        // Tall jungle clumps: the stand-in for foliage until Milestone 2.
        Jungle(new Vector3(-18f, 0f, 6f), new Vector3(6f, 3.5f, 4f));
        Jungle(new Vector3(20f, 0f, 9f), new Vector3(5f, 3.5f, 5f));
        Jungle(new Vector3(-30f, 0f, -26f), new Vector3(8f, 3.5f, 6f));
        Jungle(new Vector3(32f, 0f, -24f), new Vector3(6f, 3.5f, 8f));
        Jungle(new Vector3(6f, 0f, -20f), new Vector3(4f, 3.5f, 4f));
        Jungle(new Vector3(-36f, 0f, 30f), new Vector3(7f, 3.5f, 6f));
        Jungle(new Vector3(36f, 0f, 32f), new Vector3(6f, 3.5f, 7f));

        BuildMarkers();
    }

    private void BuildLighting()
    {
        var sun = new DirectionalLight3D
        {
            Name = "Sun",
            RotationDegrees = new Vector3(-52f, -35f, 0f),
            LightEnergy = 1.2f,
            ShadowEnabled = true
        };
        AddChild(sun);

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            SsaoEnabled = true
        };
        AddChild(new WorldEnvironment { Name = "Environment", Environment = env });
    }

    private void BuildGround()
    {
        // 2 m checker so movement speed and distances read clearly.
        var img = Image.CreateEmpty(2, 2, false, Image.Format.Rgb8);
        img.SetPixel(0, 0, new Color(0.30f, 0.36f, 0.22f));
        img.SetPixel(1, 1, new Color(0.30f, 0.36f, 0.22f));
        img.SetPixel(1, 0, new Color(0.27f, 0.33f, 0.20f));
        img.SetPixel(0, 1, new Color(0.27f, 0.33f, 0.20f));
        var groundMat = new StandardMaterial3D
        {
            AlbedoTexture = ImageTexture.CreateFromImage(img),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Uv1Triplanar = true,
            Uv1Scale = new Vector3(0.25f, 0.25f, 0.25f),
            Roughness = 0.95f
        };

        float size = HalfExtent * 2f;
        var body = new StaticBody3D { Name = "Ground", CollisionLayer = PhysicsLayers.World };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(size, 1f, size) }, Position = new Vector3(0f, -0.5f, 0f) });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size, 1f, size) }, Position = new Vector3(0f, -0.5f, 0f), MaterialOverride = groundMat });
        _nav.AddChild(body);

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
    private void Block(Vector3 basePos, Vector3 size, StandardMaterial3D? mat, float yawDeg = 0f)
    {
        var body = new StaticBody3D
        {
            CollisionLayer = PhysicsLayers.World,
            Position = basePos + new Vector3(0f, size.Y * 0.5f, 0f),
            RotationDegrees = new Vector3(0f, yawDeg, 0f)
        };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        if (mat != null)
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = mat });
        _nav.AddChild(body);
    }

    private void Block(Vector3 basePos, Vector3 size) => Block(basePos, size, _wall);

    private void Rock(Vector3 pos, float size, float yaw) =>
        Block(pos, new Vector3(size, size * 0.8f, size * 1.2f), _rock, yaw);

    private void Jungle(Vector3 pos, Vector3 size) => Block(pos, size, _jungle);

    private void Hut(Vector3 center, float width, float depth, bool doorSouth)
    {
        const float h = 2.6f, t = 0.3f, door = 1.8f;
        float hw = width * 0.5f, hd = depth * 0.5f;
        Block(center + new Vector3(-hw, 0f, 0f), new Vector3(t, h, depth));
        Block(center + new Vector3(hw, 0f, 0f), new Vector3(t, h, depth));

        float doorZ = doorSouth ? hd : -hd;
        float solidZ = doorSouth ? -hd : hd;
        Block(center + new Vector3(0f, 0f, solidZ), new Vector3(width, h, t));
        float side = (width - door) * 0.5f;
        Block(center + new Vector3(-hw + side * 0.5f, 0f, doorZ), new Vector3(side, h, t));
        Block(center + new Vector3(hw - side * 0.5f, 0f, doorZ), new Vector3(side, h, t));
    }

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
