using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.World;

/// <summary>
/// Scenery that makes the battlefield a jungle: a grass carpet, palm trees, real-looking rocks.
/// Grass is pure decoration (one MultiMesh, one draw call). Palms have a solid trunk that blocks movement,
/// bullets and sight, but not cover generation (not a box). Rocks keep their box collider for gameplay and cover.
/// </summary>
public static class JungleDressing
{
    /// <summary>Scatters <paramref name="count"/> grass tufts over the square map. Sways with the foliage shader.</summary>
    public static MultiMeshInstance3D Grass(Node3D parent, float halfExtent, int count, RandomNumberGenerator rng)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = VegetationMeshes.BuildGrassTuftMesh()
        };
        mm.InstanceCount = count;
        for (int i = 0; i < count; i++)
        {
            var pos = new Vector3(rng.RandfRange(-halfExtent, halfExtent), 0f, rng.RandfRange(-halfExtent, halfExtent));
            float s = rng.RandfRange(0.7f, 1.5f);
            var basis = new Basis(Vector3.Up, rng.RandfRange(0f, Mathf.Tau)).Scaled(new Vector3(s, s * rng.RandfRange(0.8f, 1.3f), s));
            mm.SetInstanceTransform(i, new Transform3D(basis, pos));
            mm.SetInstanceColor(i, JungleMaterials.RandomTint(rng));
        }
        var mmi = new MultiMeshInstance3D
        {
            Name = "Grass",
            Multimesh = mm,
            MaterialOverride = JungleMaterials.Grass,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(mmi);
        return mmi;
    }

    /// <summary>
    /// A palm tree at <paramref name="position"/>. The trunk collider goes under <paramref name="navParent"/>
    /// so the navmesh routes around it.
    /// </summary>
    public static void Palm(Node3D navParent, Vector3 position, RandomNumberGenerator rng)
    {
        float height = rng.RandfRange(5f, 7.5f);
        float leanX = rng.RandfRange(-1.2f, 1.2f), leanZ = rng.RandfRange(-1.2f, 1.2f);

        var body = new StaticBody3D { Name = "Palm", Position = position, CollisionLayer = PhysicsLayers.World };
        body.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = 0.3f, Height = 2.4f },
            Position = new Vector3(0f, 1.2f, 0f)
        });
        body.AddChild(new MeshInstance3D
        {
            Mesh = VegetationMeshes.BuildCurvedTrunkMesh(height, 0.24f, 0.14f, leanX, leanZ, 7, 7, flareBase: true),
            MaterialOverride = JungleMaterials.Bark
        });

        // Crown: fronds radiating from the top of the (curved) trunk.
        var crown = new Node3D { Position = new Vector3(leanX, height - 0.1f, leanZ) };
        body.AddChild(crown);
        int fronds = rng.RandiRange(7, 10);
        for (int i = 0; i < fronds; i++)
        {
            float yaw = i * Mathf.Tau / fronds + rng.RandfRange(-0.2f, 0.2f);
            var frond = new MeshInstance3D
            {
                Mesh = VegetationMeshes.BuildPalmFrondMesh(),
                MaterialOverride = JungleMaterials.Fronds,
                Rotation = new Vector3(rng.RandfRange(-0.15f, 0.35f), yaw, 0f),
                Scale = Vector3.One * rng.RandfRange(1.0f, 1.35f)
            };
            frond.SetInstanceShaderParameter("tint", JungleMaterials.RandomTint(rng));
            crown.AddChild(frond);
        }
        navParent.AddChild(body);
    }

    /// <summary>The faceted rock mesh, scaled to fill a box collider of <paramref name="size"/> (centred on the body).</summary>
    public static MeshInstance3D RockVisual(Vector3 size)
    {
        // Native mesh bounds: x 1.2, y 0.54 (from -0.06), z 1.16.
        var scale = new Vector3(size.X / 1.2f, size.Y / 0.54f, size.Z / 1.16f);
        return new MeshInstance3D
        {
            Mesh = VegetationMeshes.BuildLowPolyRockMesh(),
            MaterialOverride = JungleMaterials.Rock,
            Scale = scale * 1.08f, // a touch bigger than the collider so nothing clips into thin air
            Position = new Vector3(0f, -size.Y * 0.5f + 0.06f * scale.Y, 0f)
        };
    }
}
