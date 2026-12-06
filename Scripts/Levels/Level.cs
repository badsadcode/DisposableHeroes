using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;

namespace DisposableHeroes.Levels;

/// <summary>A group of enemies: where they start and the points they patrol between.</summary>
public sealed record EnemySpawn(Vector3 Position, List<Vector3> Patrol);

/// <summary>
/// Base for every playable level. A level scene provides:
///   Navigation (NavigationRegion3D): all walkable/blocking static geometry goes under it
///   SquadSpawn (Marker3D)
///   EnemySpawns (Node3D): one Marker3D per enemy, whose own Marker3D children are its patrol points
///   DevAdvanceTarget (Marker3D, optional): where --auto-advance sends the squad
/// Solid obstacles that should offer cover go in the "cover" group (box collision shapes).
/// Authored levels can provide these directly in the scene. GreyboxLevel builds them in code.
/// </summary>
public partial class Level : Node3D
{
    [Export] public float HalfExtent { get; set; } = 50f;

    public NavigationRegion3D Navigation { get; private set; } = null!;
    public Vector3 SquadSpawn { get; private set; }
    public Vector3? DevAdvanceTarget { get; private set; }
    public List<EnemySpawn> EnemySpawns { get; } = new();

    /// <summary>Builds content (if procedural), reads markers and bakes the navmesh. Call once, after adding to the tree.</summary>
    public void Prepare()
    {
        BuildContent();
        Navigation = GetNode<NavigationRegion3D>("Navigation");
        ReadMarkers();
        BakeNavigation();
    }

    /// <summary>Override to generate geometry and markers in code.</summary>
    protected virtual void BuildContent() { }

    private void ReadMarkers()
    {
        SquadSpawn = GetNode<Marker3D>("SquadSpawn").GlobalPosition;
        DevAdvanceTarget = GetNodeOrNull<Marker3D>("DevAdvanceTarget")?.GlobalPosition;

        EnemySpawns.Clear();
        var root = GetNodeOrNull<Node3D>("EnemySpawns");
        if (root == null) return;
        foreach (Node n in root.GetChildren())
        {
            if (n is not Marker3D marker) continue;
            var patrol = new List<Vector3>();
            foreach (Node p in marker.GetChildren())
                if (p is Marker3D pm) patrol.Add(pm.GlobalPosition);
            EnemySpawns.Add(new EnemySpawn(marker.GlobalPosition, patrol));
        }
    }

    private void BakeNavigation()
    {
        var mesh = Navigation.NavigationMesh ?? new NavigationMesh();
        // Agent sizes must be multiples of the cell size/height, or Recast rounds them (with warnings).
        mesh.AgentRadius = 0.5f;
        mesh.AgentHeight = 1.5f;
        mesh.AgentMaxClimb = 0.25f;
        mesh.AgentMaxSlope = 40f;
        mesh.CellSize = 0.25f;
        mesh.CellHeight = 0.25f;
        mesh.GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders;
        mesh.GeometryCollisionMask = PhysicsLayers.NavigationObstacles;
        mesh.GeometrySourceGeometryMode = NavigationMesh.SourceGeometryMode.RootNodeChildren;
        Navigation.NavigationMesh = mesh;
        Navigation.BakeNavigationMesh(false); // synchronous: units spawn right after
        GD.Print($"[DH] Navmesh baked: {mesh.GetPolygonCount()} polygons");
        CoverSystem.Current?.RequestGeneration(Navigation.GetNavigationMap());
    }
}
