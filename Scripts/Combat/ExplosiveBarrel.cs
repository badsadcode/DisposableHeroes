using Godot;
using DisposableHeroes.Fx;

namespace DisposableHeroes.Combat;

/// <summary>
/// A red fuel drum. Shoot it (or blast it) and it goes up a beat later, bigger than a grenade, so barrels next to
/// barrels chain. Neutral: it'll happily kill either side. Blocks movement and bullets like any solid prop.
/// </summary>
public partial class ExplosiveBarrel : StaticBody3D, IDamageable
{
    private const float Health = 35f;
    private const float FuseSeconds = 0.18f;

    private static StandardMaterial3D? _paint, _band;

    public Faction Faction => Faction.Neutral;
    public bool IsAlive => _health > 0f;

    private float _health = Health;

    public static ExplosiveBarrel Create(Vector3 position)
    {
        var b = new ExplosiveBarrel
        {
            Name = "Barrel",
            Position = position,
            CollisionLayer = PhysicsLayers.Destructibles,
            CollisionMask = 0
        };
        _paint ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.1f, 0.06f), Metallic = 0.35f, Roughness = 0.5f };
        _band ??= new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.85f, 0.75f), Metallic = 0.2f, Roughness = 0.6f };
        b.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.38f, Height = 1.1f }, Position = new Vector3(0f, 0.55f, 0f) });
        b.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 1.1f, RadialSegments = 14 }, MaterialOverride = _paint, Position = new Vector3(0f, 0.55f, 0f) });
        b.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.375f, BottomRadius = 0.375f, Height = 0.12f, RadialSegments = 14 }, MaterialOverride = _band, Position = new Vector3(0f, 0.75f, 0f) });
        return b;
    }

    public void ApplyDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        _health -= info.Amount;
        FxManager.Current?.ImpactDust(info.Point, -info.Direction);
        if (_health > 0f) return;

        // Cook off: a short fuse so chain reactions ripple instead of all popping on one frame.
        Node? source = info.Source;
        GetTree().CreateTimer(FuseSeconds).Timeout += () =>
        {
            if (!IsInstanceValid(this)) return;
            Vector3 at = GlobalPosition + Vector3.Up * 0.6f;
            CollisionLayer = 0;
            Hide();
            Explosions.Detonate(this, at, Explosions.Barrel, source);
            Levels.Level.Current?.RequestNavigationRebake(); // the drum no longer blocks the way
            QueueFree();
        };
    }
}
