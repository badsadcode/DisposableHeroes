using Godot;
using DisposableHeroes.Core;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Combat;

/// <summary>
/// Who can see whom. The rules of the jungle:
///   · Walls, rocks and terrain always block sight.
///   · Foliage blocks sight, except the clump you're standing in (you can peek out of a bush).
///   · Anyone within <see cref="CloseRange"/> is noticed, bush or not.
///   · Firing reveals you: a unit that shot recently can be detected through foliage (not walls)
///     by anyone within <see cref="HearingRange"/>.
/// </summary>
public static class Perception
{
    /// <summary>
    /// How far anyone can see, squad and junta alike, and what fog of war reveals. ONE number on purpose:
    /// if either side out-sees the other, someone gets shot by an enemy they can't see or shoot back at.
    /// (Playtest: enemies kept tracking at 1.3x range and outgunned the squad from inside the fog.)
    /// </summary>
    public const float SightRange = 24f;

    /// <summary>Foliage this close to the viewer doesn't block their view (they're in it, looking out).</summary>
    public const float PeekOutDistance = 2.2f;

    /// <summary>Within this distance you notice someone even through leaves.</summary>
    public const float CloseRange = 4f;

    /// <summary>A recently-fired unit is detectable through foliage within this range.</summary>
    public const float HearingRange = 30f;

    private const int MaxFoliageSkips = 4;

    /// <summary>True if <paramref name="viewer"/> has a real line of sight to <paramref name="target"/> within range.</summary>
    public static bool CanSee(Unit viewer, Unit target, float range)
    {
        Vector3 from = viewer.EyePosition;
        Vector3 to = target.CenterMass + Vector3.Up * 0.3f;
        float dist = from.DistanceTo(to);
        if (dist > range) return false;
        return IsLineClear(viewer, from, to, ignoreFoliage: dist < CloseRange);
    }

    /// <summary>Seen, or heard firing and not behind solid cover.</summary>
    public static bool CanDetect(Unit viewer, Unit target, float sightRange, float fovDegrees = 360f)
    {
        if (IsInFieldOfView(viewer, target.GlobalPosition, fovDegrees) && CanSee(viewer, target, sightRange))
            return true;
        return target.IsRevealed
               && viewer.GlobalPosition.DistanceTo(target.GlobalPosition) <= HearingRange
               && IsLineClear(viewer, viewer.EyePosition, target.CenterMass, ignoreFoliage: true);
    }

    /// <summary>
    /// Checks a sight line. Foliage near the start of the line is skipped (peeking out of a bush).
    /// </summary>
    public static bool IsLineClear(Node3D context, Vector3 from, Vector3 to, bool ignoreFoliage)
    {
        var space = context.GetWorld3D().DirectSpaceState;
        uint mask = PhysicsLayers.SolidSightBlockers | (ignoreFoliage ? 0u : PhysicsLayers.Foliage);
        var exclude = new Godot.Collections.Array<Rid>();

        for (int i = 0; i <= MaxFoliageSkips; i++)
        {
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, mask, exclude));
            if (hit.Count == 0) return true;

            bool isFoliage = hit["collider"].AsGodotObject() is FoliageClump;
            if (isFoliage && ((Vector3)hit["position"]).DistanceTo(from) < PeekOutDistance)
            {
                exclude.Add((Rid)hit["rid"]);
                continue;
            }
            return false;
        }
        return false;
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

    /// <summary>False if a friendly unit stands between the shooter's muzzle and the aim point.</summary>
    public static bool HasClearLineOfFire(Unit shooter, Vector3 aimPoint)
    {
        var query = PhysicsRayQueryParameters3D.Create(shooter.Weapon.MuzzlePosition, aimPoint,
            PhysicsLayers.OfFaction(shooter.Faction), new Godot.Collections.Array<Rid> { shooter.GetRid() });
        return shooter.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    /// <summary>Nearest living hostile the viewer can detect (see or hear firing), or null.</summary>
    public static Unit? FindNearestDetectableHostile(Unit viewer, float sightRange, float fovDegrees = 360f)
    {
        Unit? best = null;
        float bestDistSq = float.MaxValue;
        float maxRange = Mathf.Max(sightRange, HearingRange);
        foreach (Node n in viewer.GetTree().GetNodesInGroup(Groups.Units))
        {
            if (n is not Unit other || !other.IsAlive || other.Faction == viewer.Faction) continue;
            float dSq = viewer.GlobalPosition.DistanceSquaredTo(other.GlobalPosition);
            if (dSq >= bestDistSq || dSq > maxRange * maxRange) continue;
            if (!CanDetect(viewer, other, sightRange, fovDegrees)) continue;
            best = other;
            bestDistSq = dSq;
        }
        return best;
    }
}
