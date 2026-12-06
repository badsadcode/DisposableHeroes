using Godot;
using DisposableHeroes.Core;
using DisposableHeroes.Units;

namespace DisposableHeroes.Combat;

/// <summary>
/// Who can see whom, and who can shoot whom without hitting a friend.
/// Milestone 2 adds foliage to SightBlockers; nothing else here should need to change.
/// </summary>
public static class Perception
{
    /// <summary>True if <paramref name="viewer"/> has an unobstructed view of <paramref name="target"/> within range.</summary>
    public static bool CanSee(Unit viewer, Unit target, float range)
    {
        Vector3 from = viewer.EyePosition;
        Vector3 to = target.CenterMass + Vector3.Up * 0.3f;
        if (from.DistanceSquaredTo(to) > range * range) return false;

        var query = PhysicsRayQueryParameters3D.Create(from, to, PhysicsLayers.SightBlockers);
        return viewer.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    /// <summary>True if <paramref name="point"/> is within the viewer's horizontal field of view.</summary>
    public static bool IsInFieldOfView(Unit viewer, Vector3 point, float fovDegrees)
    {
        if (fovDegrees >= 359f) return true;
        Vector3 to = point - viewer.GlobalPosition;
        to.Y = 0f;
        if (to.LengthSquared() < 0.01f) return true;
        Vector3 fwd = viewer.Forward;
        fwd.Y = 0f;
        return Mathf.RadToDeg(fwd.Normalized().AngleTo(to.Normalized())) <= fovDegrees * 0.5f;
    }

    /// <summary>False if a friendly unit stands between the shooter's muzzle and the target.</summary>
    public static bool HasClearLineOfFire(Unit shooter, Vector3 aimPoint)
    {
        var query = PhysicsRayQueryParameters3D.Create(shooter.Weapon.MuzzlePosition, aimPoint,
            PhysicsLayers.OfFaction(shooter.Faction), new Godot.Collections.Array<Rid> { shooter.GetRid() });
        return shooter.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    /// <summary>Nearest living hostile the viewer can see, or null.</summary>
    public static Unit? FindNearestVisibleHostile(Unit viewer, float range, float fovDegrees = 360f)
    {
        Unit? best = null;
        float bestDistSq = range * range;
        foreach (Node n in viewer.GetTree().GetNodesInGroup(Groups.Units))
        {
            if (n is not Unit other || !other.IsAlive || other.Faction == viewer.Faction) continue;
            float dSq = viewer.GlobalPosition.DistanceSquaredTo(other.GlobalPosition);
            if (dSq >= bestDistSq) continue;
            if (!IsInFieldOfView(viewer, other.GlobalPosition, fovDegrees)) continue;
            if (!CanSee(viewer, other, range)) continue;
            best = other;
            bestDistSq = dSq;
        }
        return best;
    }
}
