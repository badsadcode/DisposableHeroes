using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Squad;

/// <summary>
/// One move order for a group of soldiers.
///
/// While travelling, the soldier nearest the destination leads, walking the navmesh path; every other
/// soldier follows the leader's breadcrumb trail at a fixed spacing (a column, like a snake).
/// When the leader arrives, followers fan out into a wedge facing the direction of travel, each one
/// snapping to real cover if there is some within a couple of metres of his slot.
/// "Hide behind that": if the order was given right next to a wall/rock/sandbags, there is no wedge. The squad
/// lines up along that obstacle on the clicked side instead (playtest: the wedge left men standing in the open
/// next to the wall they were sent to hide behind).
/// If the leader dies, the next soldier takes over.
/// A held move button steers the column with <see cref="Redirect"/>: same leader, same trail, new goal.
/// </summary>
public sealed class ColumnMovement
{
    private const float Spacing = 1.8f;          // metres between soldiers in the column
    private const float TrailStep = 0.35f;       // breadcrumb resolution
    private const float ReissueDistance = 0.6f;  // don't re-path followers for tiny target changes
    private const int MaxTrailPoints = 400;
    private const float WedgeSide = 1.6f;
    private const float WedgeBack = 1.7f;
    private const float CoverSnapRadius = 2.5f;
    private const float MaxDetourRatio = 1.5f;   // a formation spot may cost at most 1.5x the straight walk...
    private const float MaxDetourSlack = 3f;     // ...plus a few metres

    private readonly List<Unit> _units;
    private readonly List<Vector3> _trail = new(); // newest first
    private readonly Dictionary<Unit, Vector3> _issued = new();
    private Vector3 _destination;
    private Vector3 _travelDir;
    private Unit? _leader;
    private bool _arrived;
    private List<CoverPoint>? _coverLine;   // set when this is a "take cover" order

    public bool IsFinished { get; private set; }

    /// <summary>True if the squad will line up along cover instead of forming a wedge.</summary>
    public bool TakingCover => _coverLine is { Count: > 0 };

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

        PlanCover(destination, centroid);
        SetLeader(_units[0]);
    }

    /// <summary>Decides between "wedge here" and "line up behind that cover", and where the leader heads.</summary>
    private void PlanCover(Vector3 clicked, Vector3 approachFrom)
    {
        _coverLine = CoverSystem.Current?.CoverLine(clicked, approachFrom, _units.Count, _units);
        if (_coverLine is { Count: > 0 })
        {
            _destination = _coverLine[0].Position;
            _coverLine[0].Occupant = _units[0];
        }
    }

    public bool Contains(Unit u) => _units.Contains(u);

    /// <summary>
    /// Changes where the column is heading without rebuilding it: the leader keeps leading and the
    /// followers keep walking his trail. Used while the player holds the move button and sweeps the cursor.
    /// </summary>
    public void Redirect(Vector3 destination)
    {
        if (IsFinished || _leader == null) return;
        _destination = destination;
        Vector3 d = destination - _leader.GlobalPosition;
        d.Y = 0f;
        if (d.LengthSquared() > 0.01f) _travelDir = d.Normalized();
        PlanCover(destination, _leader.GlobalPosition);
        _arrived = false;
        _leader.MoveTo(_destination);
        _issued[_leader] = _destination;
    }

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

    /// <summary>Where follower <paramref name="index"/> ends up: along the cover line, or in the wedge.</summary>
    private Vector3 FormationSlot(int index) => TakingCover ? CoverSlot(index) : WedgeSlot(index);

    /// <summary>
    /// Follower <paramref name="index"/>'s spot along the cover line. More soldiers than cover points: the extras
    /// kneel just behind the line, close to the obstacle, instead of standing out in the open.
    /// </summary>
    private Vector3 CoverSlot(int index)
    {
        Unit u = _units[index];
        Rid map = _leader!.Agent.GetNavigationMap();
        var line = _coverLine!;
        if (index < line.Count && Reachable(map, u, line[index].Position))
        {
            line[index].Occupant = u;
            return line[index].Position;
        }

        CoverPoint anchor = line[0];
        Vector3 along = new(-anchor.Normal.Z, 0f, anchor.Normal.X);
        int extra = Mathf.Max(0, index - line.Count);
        float side = extra % 2 == 0 ? 1f : -1f;
        Vector3 spot = NavigationServer3D.MapGetClosestPoint(map,
            anchor.Position + anchor.Normal * 1.6f + along * side * (0.8f + 1.4f * (extra / 2)));
        return Reachable(map, u, spot) ? spot : _destination;
    }

    /// <summary>Wedge slot <paramref name="index"/> around the destination, pointing along the direction of travel.</summary>
    private Vector3 WedgeSlot(int index)
    {
        int row = (index + 1) / 2;
        float side = index % 2 == 1 ? -1f : 1f;
        Vector3 local = new(side * WedgeSide * row, 0f, WedgeBack * row); // +Z is behind the point man
        Basis facing = Basis.LookingAt(_travelDir, Vector3.Up);
        Vector3 slot = _destination + facing * local;

        Unit u = _units[index];
        Rid map = _leader!.Agent.GetNavigationMap();

        // Prefer real cover near the slot, protecting from whatever lies ahead, as long as getting there
        // doesn't mean a lone walk around the far side of an obstacle.
        Vector3 assumedThreat = _destination + _travelDir * 15f;
        if (CoverSystem.Current?.FindCover(u, slot, assumedThreat, CoverSnapRadius, 0f, 1000f) is CoverPoint cover
            && Reachable(map, u, cover.Position))
        {
            cover.Occupant = u;
            return cover.Position;
        }

        Vector3 open = NavigationServer3D.MapGetClosestPoint(map, slot);
        if (Reachable(map, u, open)) return open;

        // The slot is through a wall or round the back of something: tuck in right behind the point man,
        // or failing that, stand with him (avoidance spreads them out).
        Vector3 tuck = NavigationServer3D.MapGetClosestPoint(map, _destination - _travelDir * (WedgeBack * 0.6f * row));
        return Reachable(map, u, tuck) ? tuck : _destination;
    }

    /// <summary>
    /// A final spot is only acceptable if it's on the same side of any wall as the point the player chose
    /// (playtest: soldiers sent into a hut ended up outside it) and the soldier doesn't need a long walk round
    /// an obstacle to get there (playtest: one took "his" slot the long way round, alone, and died).
    /// </summary>
    private bool Reachable(Rid map, Unit u, Vector3 spot) =>
        NavigationUtil.SameSide(u.GetWorld3D().DirectSpaceState, _destination, spot)
        && !NavigationUtil.IsDetour(map, u.GlobalPosition, spot, MaxDetourRatio, MaxDetourSlack);

    private void Issue(Unit u, Vector3 target, bool force)
    {
        if (!force && _issued.TryGetValue(u, out Vector3 last) && last.DistanceTo(target) < ReissueDistance)
            return;
        u.MoveTo(target);
        _issued[u] = target;
    }
}
