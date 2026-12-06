using System.Collections.Generic;
using Godot;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.Units;

namespace DisposableHeroes.Combat;

/// <summary>How big a bang: damage radius, damage at the centre, and how big it LOOKS (1 = hand grenade).</summary>
public readonly record struct ExplosionSpec(float Radius, float Damage, float VisualScale);

/// <summary>
/// Detonations. Damage rules:
///   · full damage in the inner 35% of the radius, falling to 15% at the edge
///   · a wall or rock between the blast and a unit absorbs 75% of it (cover matters)
///   · it hurts EVERYONE in range, your own squad included: the blast radius is shown when you throw
///   · anyone within 1.8x the radius gets suppressed
/// </summary>
public static class Explosions
{
    public static readonly ExplosionSpec Grenade = new(5.5f, 150f, 1f);
    public static readonly ExplosionSpec Barrel = new(6.5f, 170f, 1.6f);

    private const uint Hittable = PhysicsLayers.Squad | PhysicsLayers.Enemies | PhysicsLayers.Foliage | PhysicsLayers.Destructibles;

    public static void Detonate(Node3D context, Vector3 position, ExplosionSpec spec, Node? source)
    {
        CombatStats.Explosions++;
        ExplosionFx.Spawn(position, spec.Radius, spec.VisualScale);
        EventBus.Instance?.RaiseExplosion(position, spec.Radius);

        var space = context.GetWorld3D().DirectSpaceState;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = spec.Radius },
            Transform = new Transform3D(Basis.Identity, position),
            CollisionMask = Hittable
        };

        var done = new HashSet<GodotObject>();
        foreach (var hit in space.IntersectShape(query, 128))
        {
            var collider = hit["collider"].AsGodotObject();
            if (collider is not IDamageable target || !target.IsAlive || !done.Add(collider)) continue;

            Vector3 targetPos = collider is Unit u ? u.CenterMass : ((Node3D)collider).GlobalPosition + Vector3.Up * 0.5f;
            float dist = position.DistanceTo(targetPos);
            float amount = spec.Damage * Falloff(dist / spec.Radius);
            if (collider is Unit && Shielded(space, position, targetPos)) amount *= 0.25f;

            Vector3 dir = (targetPos - position).Normalized();
            target.ApplyDamage(new DamageInfo(amount, targetPos, dir, source, DamageKind.Explosive));
        }

        Suppress(context, position, spec.Radius * 1.8f);
    }

    private static float Falloff(float t) => t <= 0.35f ? 1f : Mathf.Lerp(1f, 0.15f, (t - 0.35f) / 0.65f);

    private static bool Shielded(PhysicsDirectSpaceState3D space, Vector3 from, Vector3 to)
    {
        var q = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * 0.3f, to, PhysicsLayers.SolidSightBlockers);
        return space.IntersectRay(q).Count > 0;
    }

    private static void Suppress(Node3D context, Vector3 position, float radius)
    {
        foreach (Node n in context.GetTree().GetNodesInGroup(Groups.Units))
        {
            if (n is not Unit u || !u.IsAlive) continue;
            float d = u.GlobalPosition.DistanceTo(position);
            if (d < radius) u.AddSuppression(0.6f * (1f - d / radius));
        }
    }
}
