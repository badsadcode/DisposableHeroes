using System.Collections.Generic;
using Godot;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Combat;

/// <summary>A spot right next to an obstacle where a soldier is protected from one side.</summary>
public sealed class CoverPoint
{
    public Vector3 Position;
    /// <summary>Horizontal direction pointing AWAY from the obstacle. Threats should be on the other side.</summary>
    public Vector3 Normal;
    /// <summary>High cover (walls, big rocks) hides you completely; low cover (sandbags) you shoot over.</summary>
    public bool High;
    /// <summary>Who claimed it. Stale claims (unit dead or wandered off) count as free.</summary>
    public Unit? Occupant;
}

/// <summary>
/// Cover points for the mission, generated around every StaticBody3D in the "cover" group
/// (box-shaped obstacles, at least knee-high). Answers "where can I hide from that?".
/// </summary>
public partial class CoverSystem : Node
{
    public const string CoverGroup = "cover";

    public static CoverSystem? Current { get; private set; }

    private const float Standoff = 0.8f;        // distance from the obstacle face
    private const float Spacing = 1.4f;         // between points along a face
    private const float MinCoverHeight = 0.6f;
    private const float HighCoverHeight = 1.5f;
    private const float ClaimRadius = 2.5f;

    /// <summary>How much of the threat direction a point must face to count as protected (cosine).</summary>
    private const float ProtectsCos = 0.35f;

    public IReadOnlyList<CoverPoint> Points => _points;
    private readonly List<CoverPoint> _points = new();
    private Rid _navMap;
    private bool _generated;
    private int _rejected;

    public override void _EnterTree() => Current = this;

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    /// <summary>Called by the level after baking. Generation waits until the navigation map has synced.</summary>
    public void RequestGeneration(Rid navMap)
    {
        _navMap = navMap;
        _generated = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_generated || !NavigationUtil.IsMapLive(_navMap)) return;
        _generated = true;
        Generate();
        GD.Print($"[DH] Cover points generated: {_points.Count} (rejected {_rejected})");
    }

    // ---- Queries ----

    public static bool Protects(CoverPoint p, Vector3 threat)
    {
        Vector3 toThreat = threat - p.Position;
        toThreat.Y = 0f;
        if (toThreat.LengthSquared() < 0.01f) return false;
        return toThreat.Normalized().Dot(-p.Normal) > ProtectsCos;
    }

    public static bool IsFreeFor(CoverPoint p, Unit? unit)
    {
        var o = p.Occupant;
        if (o == null || o == unit || !GodotObject.IsInstanceValid(o) || !o.IsAlive) return true;
        bool there = o.GlobalPosition.DistanceTo(p.Position) < ClaimRadius;
        bool heading = o.HasDestination && o.Destination.DistanceTo(p.Position) < 0.5f;
        return !there && !heading;
    }

    /// <summary>The cover point the unit is standing at, if any.</summary>
    public CoverPoint? CoverAt(Vector3 position, float maxDistance = 1.0f)
    {
        CoverPoint? best = null;
        float bestSq = maxDistance * maxDistance;
        foreach (var p in _points)
        {
            float dSq = p.Position.DistanceSquaredTo(position);
            if (dSq < bestSq) { best = p; bestSq = dSq; }
        }
        return best;
    }

    /// <summary>
    /// Best free cover near <paramref name="near"/> that protects from <paramref name="threat"/>,
    /// keeping the threat between <paramref name="minThreatDist"/> and <paramref name="maxThreatDist"/>.
    /// </summary>
    public CoverPoint? FindCover(Unit unit, Vector3 near, Vector3 threat, float searchRadius,
                                 float minThreatDist = 4f, float maxThreatDist = 30f)
    {
        CoverPoint? best = null;
        float bestScore = float.MaxValue;
        float searchSq = searchRadius * searchRadius;
        foreach (var p in _points)
        {
            float dSq = p.Position.DistanceSquaredTo(near);
            if (dSq > searchSq) continue;
            if (!IsFreeFor(p, unit) || !Protects(p, threat)) continue;
            float threatDist = p.Position.DistanceTo(threat);
            if (threatDist < minThreatDist || threatDist > maxThreatDist) continue;
            float score = Mathf.Sqrt(dSq) + (p.High ? 0f : 0.5f);
            if (score < bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    /// <summary>
    /// A cover point you can FIGHT from: the obstacle blocks a shot at your hips, and from eye height you can
    /// still see and shoot <paramref name="threatChest"/> (over sandbags, round a corner). The middle of a tall
    /// wall fails this: it hides you, but you can't fight from it.
    /// </summary>
    public bool IsFiringPosition(CoverPoint p, Vector3 threatChest)
    {
        if (!Shelters(p, threatChest)) return false; // nothing actually in the way
        var space = GetViewport().FindWorld3D().DirectSpaceState;
        var eye = PhysicsRayQueryParameters3D.Create(p.Position + Vector3.Up * 1.45f, threatChest, PhysicsLayers.SolidSightBlockers);
        return space.IntersectRay(eye).Count == 0;
    }

    /// <summary>The obstacle really is between <paramref name="threatChest"/> and someone at this point (checked at hip height).</summary>
    public bool Shelters(CoverPoint p, Vector3 threatChest)
    {
        var space = GetViewport().FindWorld3D().DirectSpaceState;
        var hip = PhysicsRayQueryParameters3D.Create(threatChest, p.Position + Vector3.Up * 0.5f, PhysicsLayers.SolidSightBlockers);
        return space.IntersectRay(hip).Count > 0;
    }

    /// <summary>
    /// Best free firing position near <paramref name="near"/> against <paramref name="threatChest"/>.
    /// Only the closest few candidates are ray-tested, so this stays cheap.
    /// </summary>
    public CoverPoint? FindFiringPosition(Unit unit, Vector3 near, Vector3 threatChest, float searchRadius,
                                          float minThreatDist, float maxThreatDist)
    {
        var candidates = new List<(CoverPoint p, float score)>();
        foreach (var p in _points)
        {
            float d = FlatDistance(p.Position, near);
            if (d > searchRadius || !IsFreeFor(p, unit) || !Protects(p, threatChest)) continue;
            float threatDist = FlatDistance(p.Position, threatChest);
            if (threatDist < minThreatDist || threatDist > maxThreatDist) continue;
            candidates.Add((p, d + (p.High ? 0.5f : 0f)));
        }
        candidates.Sort((a, b) => a.score.CompareTo(b.score));
        for (int i = 0; i < candidates.Count && i < MaxFiringChecks; i++)
            if (IsFiringPosition(candidates[i].p, threatChest)) return candidates[i].p;
        return null;
    }

    /// <summary>
    /// Next bound when moving toward <paramref name="toward"/>: free cover within <paramref name="maxStep"/> that is
    /// at least a few metres closer to it and protects from <paramref name="threat"/> (default: the goal itself,
    /// i.e. advancing on it). Null = no such cover (move in the open).
    /// </summary>
    public CoverPoint? FindHop(Unit unit, Vector3 toward, float maxStep = 12f, Vector3? threat = null)
    {
        Vector3 danger = threat ?? toward;
        Vector3 from = unit.GlobalPosition;
        float startDist = FlatDistance(from, toward);
        CoverPoint? best = null;
        float bestScore = float.MaxValue;
        foreach (var p in _points)
        {
            float step = FlatDistance(p.Position, from);
            if (step > maxStep || step < 2f || !IsFreeFor(p, unit) || !Protects(p, danger)) continue;
            float remaining = FlatDistance(p.Position, toward);
            if (remaining > startDist - 3f) continue; // must actually gain ground
            float score = step + remaining * 0.5f;
            if (score < bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    private const int MaxFiringChecks = 10;

    /// <summary>
    /// "Hide behind that": if <paramref name="clicked"/> is right next to an obstacle, returns up to
    /// <paramref name="count"/> cover points lining that obstacle on the clicked side, nearest first. They all
    /// protect from the far side of the obstacle. Null if the click wasn't next to any cover.
    /// <paramref name="approachFrom"/> breaks ties when the click lands on top of a wall: prefer our side.
    /// Points already claimed by units outside <paramref name="group"/> are skipped.
    /// </summary>
    public List<CoverPoint>? CoverLine(Vector3 clicked, Vector3 approachFrom, int count, ICollection<Unit> group)
    {
        // 1. The anchor: the cover point nearest the click, favouring the side we're coming from, and never one
        //    through a wall from where the player clicked (inside a hut stays inside the hut).
        Vector3 clickOnMesh = NavigationServer3D.MapGetClosestPoint(_navMap, clicked);
        clickOnMesh.Y = 0f;
        var space = GetViewport().FindWorld3D().DirectSpaceState;
        CoverPoint? anchor = null;
        float bestScore = float.MaxValue;
        foreach (var p in _points)
        {
            float d = FlatDistance(p.Position, clicked);
            if (d > LineClickRadius || !FreeForGroup(p, group)) continue;
            if (!NavigationUtil.SameSide(space, clickOnMesh, p.Position)) continue;
            Vector3 toUs = approachFrom - p.Position;
            toUs.Y = 0f;
            float score = d + (p.Normal.Dot(toUs) < 0f ? 3f : 0f);
            if (score < bestScore) { bestScore = score; anchor = p; }
        }
        if (anchor == null) return null;

        // 2. Everything along that obstacle that hides from the same direction, nearest to the anchor first.
        Vector3 farSide = anchor.Position - anchor.Normal * 15f;
        var line = new List<CoverPoint>();
        foreach (var p in _points)
            if (FlatDistance(p.Position, anchor.Position) <= LineSpreadRadius && Protects(p, farSide) && FreeForGroup(p, group)
                && NavigationUtil.SameSide(space, anchor.Position, p.Position))
                line.Add(p);
        line.Sort((a, b) => a.Position.DistanceSquaredTo(anchor.Position).CompareTo(b.Position.DistanceSquaredTo(anchor.Position)));
        if (line.Count > count) line.RemoveRange(count, line.Count - count);
        return line;
    }

    private const float LineClickRadius = 3f;   // how close to cover a click must land to mean "hide here"
    private const float LineSpreadRadius = 8f;  // how far along the obstacle the squad may spread

    /// <summary>Free, claimed by one of our own group (they're about to move anyway), or claimed by someone long gone.</summary>
    private static bool FreeForGroup(CoverPoint p, ICollection<Unit> group) =>
        p.Occupant == null || group.Contains(p.Occupant) || IsFreeFor(p, null);

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    // ---- Generation ----

    private void Generate()
    {
        _points.Clear();
        _rejected = 0;
        foreach (Node n in GetTree().GetNodesInGroup(CoverGroup))
        {
            if (n is not StaticBody3D body) continue;
            foreach (Node c in body.GetChildren())
                if (c is CollisionShape3D { Shape: BoxShape3D box } shape)
                    AddBoxCover(shape.GlobalTransform, box.Size);
        }
    }

    private void AddBoxCover(Transform3D xform, Vector3 size)
    {
        if (size.Y < MinCoverHeight) return;
        bool high = size.Y >= HighCoverHeight;
        Vector3 half = size * 0.5f;

        // Four vertical faces: local normal, the axis along the face, and the face length.
        AddFace(xform, new Vector3(1, 0, 0), new Vector3(0, 0, 1), half.X, half.Z, high);
        AddFace(xform, new Vector3(-1, 0, 0), new Vector3(0, 0, 1), half.X, half.Z, high);
        AddFace(xform, new Vector3(0, 0, 1), new Vector3(1, 0, 0), half.Z, half.X, high);
        AddFace(xform, new Vector3(0, 0, -1), new Vector3(1, 0, 0), half.Z, half.X, high);
    }

    private void AddFace(Transform3D xform, Vector3 localNormal, Vector3 localAlong, float halfDepth, float halfLength, bool high)
    {
        int count = Mathf.Max(1, (int)(halfLength * 2f / Spacing));
        Vector3 normal = xform.Basis * localNormal;
        normal.Y = 0f;
        normal = normal.Normalized();

        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0f : Mathf.Lerp(-halfLength + 0.5f, halfLength - 0.5f, i / (float)(count - 1));
            Vector3 local = localNormal * halfDepth + localAlong * t;
            Vector3 world = xform * local + normal * Standoff;
            world.Y = 0f;

            Vector3 snapped = NavigationServer3D.MapGetClosestPoint(_navMap, world);
            // Compare on the ground plane: the navmesh surface floats a little above the collision floor.
            Vector2 drift = new(snapped.X - world.X, snapped.Z - world.Z);
            if (drift.Length() > 0.35f) { _rejected++; continue; } // inside something else, or off the navmesh
            snapped.Y = world.Y;

            bool duplicate = false;
            foreach (var p in _points)
                if (p.Position.DistanceSquaredTo(snapped) < 0.6f * 0.6f) { duplicate = true; break; }
            if (duplicate) continue;

            _points.Add(new CoverPoint { Position = snapped, Normal = normal, High = high });
        }
    }
}
