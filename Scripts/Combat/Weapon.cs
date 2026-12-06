using Godot;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.Units;

namespace DisposableHeroes.Combat;

/// <summary>
/// A hitscan gun held by a Unit. This node sits at the grip; the muzzle is MuzzleLength along local -Z.
/// Brains decide WHEN to fire; this decides what the bullet hits.
/// </summary>
public partial class Weapon : Node3D
{
    [Export] public WeaponData Data { get; set; } = null!;

    /// <summary>Multiplies Data.SpreadDegrees. Above 1 = worse shot (recruits, enemies).</summary>
    [Export] public float SpreadMultiplier { get; set; } = 1f;

    [Export] public float MuzzleLength { get; set; } = 0.55f;

    public int AmmoInMagazine { get; private set; }
    public bool IsReloading => _reloadTimer > 0f;
    public bool IsReady => _cooldown <= 0f && _reloadTimer <= 0f && _owner.IsAlive;
    public Vector3 MuzzlePosition => GlobalTransform * new Vector3(0f, 0f, -MuzzleLength);

    private Unit _owner = null!;
    private float _cooldown;
    private float _reloadTimer;

    public void Initialize(Unit owner)
    {
        _owner = owner;
        AmmoInMagazine = Data.MagazineSize;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_cooldown > 0f) _cooldown -= dt;
        if (_reloadTimer > 0f)
        {
            _reloadTimer -= dt;
            if (_reloadTimer <= 0f) AmmoInMagazine = Data.MagazineSize;
        }
    }

    /// <summary>
    /// Fires one shot towards <paramref name="aimPoint"/>. Returns true if a shot left the barrel.
    /// <paramref name="canHitFriendlies"/>: false for automatic fire (soldiers don't gun down their mates on their own),
    /// true when the player forces fire: then it's on the player.
    /// </summary>
    public bool TryFire(Vector3 aimPoint, bool canHitFriendlies = false)
    {
        if (!IsReady) return false;
        if (AmmoInMagazine <= 0)
        {
            StartReload();
            return false;
        }

        AmmoInMagazine--;
        _cooldown = Data.FireInterval;

        Vector3 muzzle = MuzzlePosition;
        Vector3 dir = ApplySpread((aimPoint - muzzle).Normalized());
        Vector3 end = muzzle + dir * Data.Range;

        uint mask = PhysicsLayers.BulletHits;
        if (!canHitFriendlies) mask &= ~PhysicsLayers.OfFaction(_owner.Faction);
        var query = PhysicsRayQueryParameters3D.Create(muzzle, end, mask,
            new Godot.Collections.Array<Rid> { _owner.GetRid() });
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);

        if (hit.Count > 0)
        {
            end = (Vector3)hit["position"];
            var collider = hit["collider"].AsGodotObject();
            if (collider is IDamageable target && target.IsAlive)
                target.ApplyDamage(new DamageInfo(Data.Damage, end, dir, _owner, DamageKind.Bullet));
            else
                FxManager.Current?.ImpactDust(end, (Vector3)hit["normal"]);
        }

        FxManager.Current?.Tracer(muzzle, end, _owner.Faction);
        FxManager.Current?.MuzzleFlash(muzzle);
        EventBus.Instance?.RaiseShotFired(new ShotEvent(muzzle, _owner.Faction, Data.NoiseRadius, _owner));

        if (AmmoInMagazine <= 0) StartReload();
        return true;
    }

    public void StartReload()
    {
        if (_reloadTimer <= 0f && AmmoInMagazine < Data.MagazineSize)
            _reloadTimer = Data.ReloadSeconds;
    }

    private Vector3 ApplySpread(Vector3 dir)
    {
        float spread = Data.SpreadDegrees * SpreadMultiplier;
        float yaw = Mathf.DegToRad((float)GD.RandRange(-spread, spread));
        float pitch = Mathf.DegToRad((float)GD.RandRange(-spread, spread) * 0.4f);
        Vector3 d = dir.Rotated(Vector3.Up, yaw);
        Vector3 side = d.Cross(Vector3.Up);
        if (side.LengthSquared() > 0.0001f) d = d.Rotated(side.Normalized(), pitch);
        return d.Normalized();
    }
}
