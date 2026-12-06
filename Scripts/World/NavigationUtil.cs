using Godot;

namespace DisposableHeroes.World;

public static class NavigationUtil
{
    /// <summary>
    /// True once the navigation map really answers queries. The map's iteration counter goes up before its
    /// polygons are queryable (Godot 4.7, runtime-baked region); until then every closest-point query
    /// snaps to the exact origin and paths come back empty. So probe with a point that isn't the origin.
    /// </summary>
    public static bool IsMapLive(Rid map)
    {
        if (!map.IsValid || NavigationServer3D.MapGetIterationId(map) == 0) return false;
        return NavigationServer3D.MapGetClosestPoint(map, new Vector3(0.5f, 0f, 0.5f)) != Vector3.Zero;
    }

    /// <summary>
    /// True if walking from <paramref name="from"/> to <paramref name="to"/> on the navmesh is much longer than the
    /// straight line: the two points are on opposite sides of a wall, or round the back of something.
    /// Allowed walk = straight distance x <paramref name="ratio"/> + <paramref name="slack"/> metres.
    /// </summary>
    public static bool IsDetour(Rid map, Vector3 from, Vector3 to, float ratio, float slack)
    {
        Vector3[] path = NavigationServer3D.MapGetPath(map, from, to, true);
        if (path.Length < 2) return false;
        float walked = 0f;
        for (int i = 1; i < path.Length; i++) walked += path[i - 1].DistanceTo(path[i]);
        float straight = new Vector2(from.X - to.X, from.Z - to.Z).Length();
        return walked > straight * ratio + slack;
    }

    /// <summary>
    /// Same side of the wall: nothing solid on the straight line between the two spots, checked at knee height
    /// so low sandbags count too. (Playtest: soldiers sent into a hut ended up outside its front wall. A
    /// walking-distance test missed it because the doorway made the walk short.)
    /// </summary>
    public static bool SameSide(PhysicsDirectSpaceState3D space, Vector3 a, Vector3 b)
    {
        Vector3 knee = Vector3.Up * 0.5f;
        var query = PhysicsRayQueryParameters3D.Create(a + knee, b + knee, Combat.PhysicsLayers.SolidSightBlockers);
        return space.IntersectRay(query).Count == 0;
    }
}
