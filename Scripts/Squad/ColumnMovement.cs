using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Units;

namespace DisposableHeroes.Squad;

/// <summary>
/// One move order for a group of soldiers.
///
/// While travelling, the soldier nearest the destination leads, walking the navmesh path; every other
/// soldier follows the leader's breadcrumb trail at a fixed spacing (a column, like a snake).
/// When the leader arrives, followers fan out into a wedge facing the direction of travel.
/// If the leader dies, the next soldier takes over.
/// </summary>
public sealed class ColumnMovement
{
    private const float Spacing = 1.8f;          // metres between soldiers in the column
    private const float TrailStep = 0.35f;       // breadcrumb resolution
    private const float ReissueDistance = 0.6f;  // don't re-path followers for tiny target changes
    private const int MaxTrailPoints = 400;
    private const float WedgeSide = 1.6f;
    private const float WedgeBack = 1.7f;

    private readonly List<Unit> _units;
    private readonly List<Vector3> _trail = new(); // newest first
    private readonly Dictionary<Unit, Vector3> _issued = new();
    private readonly Vector3 _destination;
    private readonly Vector3 _travelDir;
    private Unit? _leader;
    private bool _arrived;

    public bool IsFinished { get; private set; }

    public ColumnMovement(IEnumerable<Unit> units, Vector3 destination)
    {
        _destination = destination;
        _units = units.Where(u => u.IsAlive)
                      .OrderBy(u => u.GlobalPosition.DistanceSquaredTo(destination))
                      .ToList();
        if (_units.Count == 0)
        {
            IsFinished = true;
            return;
        }

        Vector3 centroid = _units.Aggregate(Vector3.Zero, (acc, u) => acc + u.GlobalPosition) / _units.Count;
        Vector3 d = destination - centroid;
        d.Y = 0f;
        _travelDir = d.LengthSquared() > 0.01f ? d.Normalized() : Vector3.Forward;

        SetLeader(_units[0]);
    }

    public bool Contains(Unit u) => _units.Contains(u);

    /// <summary>Takes a soldier out of this order (he got a new one).</summary>
    public void Remove(Unit u)
    {
        _units.Remove(u);
        _issued.Remove(u);
        if (u == _leader)
        {
            _leader = null;
            if (_units.Count > 0 && !_arrived) SetLeader(_units[0]);
        }
        if (_units.Count == 0) IsFinished = true;
    }

    public void Update()
    {
        if (IsFinished) return;

        _units.RemoveAll(u => !GodotObject.IsInstanceValid(u) || !u.IsAlive);
        if (_units.Count == 0)
        {
            IsFinished = true;
            return;
        }

        if (_leader == null || !_units.Contains(_leader))
        {
            if (_arrived) _leader = _units[0];
            else SetLeader(_units[0]);
        }

        RecordTrail();

        if (!_arrived && !_leader!.HasDestination)
        {
            _arrived = true;
            for (int i = 1; i < _units.Count; i++)
                Issue(_units[i], FormationSlot(i), force: true);
        }

        if (!_arrived)
        {
            for (int i = 1; i < _units.Count; i++)
            {
                Vector3 target = SampleTrail(i * Spacing) ?? _trail[^1];
                Issue(_units[i], target, force: false);
            }
        }
        else if (_units.All(u => !u.HasDestination))
        {
            IsFinished = true;
        }
    }

    private void SetLeader(Unit u)
    {
        _leader = u;
        u.MoveTo(_destination);
        _issued[u] = _destination;
        _trail.Clear();
        _trail.Add(u.GlobalPosition);
    }

    private void RecordTrail()
    {
        Vector3 p = _leader!.GlobalPosition;
        if (p.DistanceTo(_trail[0]) < TrailStep) return;
        _trail.Insert(0, p);
        if (_trail.Count > MaxTrailPoints) _trail.RemoveAt(_trail.Count - 1);
    }

    /// <summary>The point <paramref name="distance"/> metres back along the leader's trail, or null if the trail is shorter.</summary>
    private Vector3? SampleTrail(float distance)
    {
        float travelled = 0f;
        Vector3 prev = _leader!.GlobalPosition;
        foreach (Vector3 point in _trail)
        {
            float seg = prev.DistanceTo(point);
            if (seg > 0.0001f && travelled + seg >= distance)
                return prev.Lerp(point, (distance - travelled) / seg);
            travelled += seg;
            prev = point;
        }
        return null;
    }

    /// <summary>Wedge slot <paramref name="index"/> around the destination, pointing along the direction of travel.</summary>
    private Vector3 FormationSlot(int index)
    {
        int row = (index + 1) / 2;
        float side = index % 2 == 1 ? -1f : 1f;
        Vector3 local = new(side * WedgeSide * row, 0f, WedgeBack * row); // +Z is behind the point man
        Basis facing = Basis.LookingAt(_travelDir, Vector3.Up);
        Vector3 slot = _destination + facing * local;
        return NavigationServer3D.MapGetClosestPoint(_leader!.Agent.GetNavigationMap(), slot);
    }

    private void Issue(Unit u, Vector3 target, bool force)
    {
        if (!force && _issued.TryGetValue(u, out Vector3 last) && last.DistanceTo(target) < ReissueDistance)
            return;
        u.MoveTo(target);
        _issued[u] = target;
    }
}
