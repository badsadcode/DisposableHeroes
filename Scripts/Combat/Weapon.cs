using Godot;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Combat;

/// <summary>
/// A hitscan gun held by a Unit. This node sits at the grip; the muzzle is MuzzleLength along local -Z.
/// Brains decide WHEN to fire; this decides what the bullet does:
///   · foliage: shreds it, and the bullet may punch through
///   · a unit in cover: the cover may stop it
///   · anything passing close to an enemy suppresses them
/// </summary>
public partial class Weapon : Node3D
{
    private const float NearMissRadius = 1.6f;
    private const float NearMissSuppression = 0.12f;
    private const int MaxPenetrations = 3;

    [Export] public WeaponData Data { get; set; } = null!;

    /// <summary>Multiplies Data.SpreadDegrees. Above 1 = worse shot (recruits, enemies).</summary>
    [Export] public float SpreadMultiplier { get; set; } = 1f;

    [Export] public float MuzzleLength { get; set; } = 0.55f;

    public int AmmoInMagazine { get; private set; }
    public bool IsReloading => _reloadTimer > 0f;

    /// <summary>False = bottomless: fires for as long as the trigger is held (MagazineSize 0).</summary>
    public bool HasMagazine => Data.MagazineSize > 0;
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
    /// Bullets never hit the shooter's own side: friendly fire belongs to explosives, where the blast radius is
    /// visible before you commit. (Playtest: bullet friendly fire in a moving column was a massacre, not a tactic.)
    /// </summary>
    public bool TryFire(Vector3 aimPoint)
    {
        if (!IsReady) return false;
        if (HasMagazine)
        {
            if (AmmoInMagazine <= 0)
            {
                StartReload();
                return false;
            }
            AmmoInMagazine--;
        }

        _cooldown = Data.FireInterval;
        _owner.LastShotTime = Unit.Now;

        Vector3 muzzle = MuzzlePosition;
        Vector3 dir = ApplySpread((aimPoint - muzzle).Normalized());
        Unit? unitHit;
        Vector3 end = Trace(muzzle, dir, out unitHit);

        ApplyNearMisses(muzzle, end, unitHit);

        FxManager.Current?.Tracer(muzzle, end, _owner.Faction);
        FxManager.Current?.MuzzleFlash(muzzle); // always: muzzle flashes give hidden shooters away
        Sfx.Play3D(_owner.Faction == Faction.Squad ? SfxId.RifleSquad : SfxId.RifleJunta, muzzle);
        EventBus.Instance?.RaiseShotFired(new ShotEvent(muzzle, _owner.Faction, Data.NoiseRadius, _owner));

        if (HasMagazine && AmmoInMagazine <= 0) StartReload();
        return true;
    }

    public void StartReload()
    {
        if (HasMagazine && _reloadTimer <= 0f && AmmoInMagazine < Data.MagazineSize)
            _reloadTimer = Data.ReloadSeconds;
    }

    /// <summary>Follows the bullet through foliage until it stops. Returns where it ended.</summary>
    private Vector3 Trace(Vector3 muzzle, Vector3 dir, out Unit? unitHit)
    {
        unitHit = null;
        uint mask = PhysicsLayers.BulletHits & ~PhysicsLayers.OfFaction(_owner.Faction);

        var space = GetWorld3D().DirectSpaceState;
        var exclude = new Godot.Collections.Array<Rid> { _owner.GetRid() };
        Vector3 start = muzzle;
        Vector3 end = muzzle + dir * Data.Range;

        for (int i = 0; i <= MaxPenetrations; i++)
        {
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(start, end, mask, exclude));
            if (hit.Count == 0) return end;

            Vector3 point = (Vector3)hit["position"];
            var collider = hit["collider"].AsGodotObject();

            switch (collider)
            {
                case FoliageClump clump:
                    clump.ApplyDamage(new DamageInfo(Data.Damage, point, dir, _owner, DamageKind.Bullet));
                    if (GD.Randf() < FoliageClump.BulletPenetration)
                    {
                        exclude.Add((Rid)hit["rid"]);
                        start = point;
                        CombatStats.FoliagePenetrations++;
                        continue;
                    }
                    return point;

                case Unit target when target.IsAlive:
                    float protection = target.CoverProtectionAgainst(muzzle);
                    if (target.Faction == Faction.Junta)
                    {
                        if (protection > 0f) CombatStats.EnemyShotsInCover++;
                        else CombatStats.EnemyShotsExposed++;
                    }
                    if (GD.Randf() < protection)
                    {
                        // The cover took it. Puff of dirt in front of the target, and a very nervous target.
                        Vector3 coverHit = point - dir * 0.6f;
                        CombatStats.CoverSaves++;
                        FxManager.Current?.ImpactDust(coverHit, -dir);
                        target.AddSuppression(0.15f);
                        return coverHit;
                    }
                    unitHit = target;
                    target.ApplyDamage(new DamageInfo(Data.Damage, point, dir, _owner, DamageKind.Bullet));
                    return point;

                case IDamageable damageable:
                    damageable.ApplyDamage(new DamageInfo(Data.Damage, point, dir, _owner, DamageKind.Bullet));
                    return point;

                default:
                    FxManager.Current?.ImpactDust(point, (Vector3)hit["normal"]);
                    if (point.DistanceTo(Sfx.ListenerPosition) < 25f) Sfx.Play3D(SfxId.Impact, point);
                    return point;
            }
        }
        return end;
    }

    /// <summary>Bullets whizzing past (or into cover next to) enemies of the shooter suppress them.</summary>
    private void ApplyNearMisses(Vector3 from, Vector3 to, Unit? directHit)
    {
        foreach (Node n in GetTree().GetNodesInGroup(Groups.Units))
        {
            if (n is not Unit u || u == directHit || !u.IsAlive || u.Faction == _owner.Faction) continue;
            Vector3 closest = Geometry3D.GetClosestPointToSegment(u.CenterMass, from, to);
            float d = closest.DistanceTo(u.CenterMass);
            if (d < NearMissRadius)
                u.AddSuppression(NearMissSuppression * (1f - d / NearMissRadius) + 0.03f);
        }
    }

    private Vector3 ApplySpread(Vector3 dir)
    {
        // Suppressed shooters spray.
        float spread = Data.SpreadDegrees * SpreadMultiplier * (1f + _owner.Suppression * 1.5f);
        float yaw = Mathf.DegToRad((float)GD.RandRange(-spread, spread));
        float pitch = Mathf.DegToRad((float)GD.RandRange(-spread, spread) * 0.4f);
        Vector3 d = dir.Rotated(Vector3.Up, yaw);
        Vector3 side = d.Cross(Vector3.Up);
        if (side.LengthSquared() > 0.0001f) d = d.Rotated(side.Normalized(), pitch);
        return d.Normalized();
    }
}
