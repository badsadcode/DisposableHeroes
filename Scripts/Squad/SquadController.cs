using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Fx;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Squad;

/// <summary>
/// Turns player input into squad orders.
///   LMB ground: move selected teams (column, then wedge)  ·  LMB enemy: focus fire
///   LMB squadmate: select his team  ·  LMB drag: box-select teams  ·  RMB hold: fire at cursor
///   1 / 2 / TAB: select team A / team B / everyone
/// </summary>
public partial class SquadController : Node3D
{
    private const float DragThreshold = 10f;
    private static readonly Color MoveColor = new(0.95f, 0.85f, 0.35f);
    private static readonly Color AttackColor = new(1f, 0.25f, 0.2f);

    public List<Fireteam> Teams { get; } = new();
    public List<Unit> Soldiers { get; } = new();

    /// <summary>Screen-space drag rectangle while box-selecting, for the HUD to draw.</summary>
    public Rect2? DragRect { get; private set; }

    private readonly HashSet<Fireteam> _selected = new();
    private readonly List<ColumnMovement> _orders = new();
    private TacticalCamera _camera = null!;
    private bool _mouseDown;
    private Vector2 _dragStart;
    private bool _holdingFire;

    public void Setup(IReadOnlyList<Unit> soldiers, TacticalCamera camera)
    {
        _camera = camera;
        Soldiers.AddRange(soldiers);

        var alpha = new Fireteam("ALPHA", new Color(1f, 0.72f, 0.2f));
        var bravo = new Fireteam("BRAVO", new Color(0.3f, 0.82f, 0.95f));
        int half = (soldiers.Count + 1) / 2;
        for (int i = 0; i < soldiers.Count; i++)
            (i < half ? alpha : bravo).Members.Add(soldiers[i]);
        Teams.Add(alpha);
        Teams.Add(bravo);

        SelectAll();
    }

    public bool IsSelected(Fireteam team) => _selected.Contains(team);

    public Fireteam? TeamOf(Unit u) => Teams.FirstOrDefault(t => t.Members.Contains(u));

    public IEnumerable<Unit> SelectedSoldiers =>
        Teams.Where(_selected.Contains).SelectMany(t => t.Alive);

    /// <summary>Average position of the selected, living soldiers (camera follow target).</summary>
    public Vector3? SelectedCentroid()
    {
        var units = SelectedSoldiers.ToList();
        if (units.Count == 0) units = Soldiers.Where(s => s.IsAlive).ToList();
        if (units.Count == 0) return null;
        return units.Aggregate(Vector3.Zero, (acc, u) => acc + u.GlobalPosition) / units.Count;
    }

    // ---- Selection ----

    public void SelectTeam(int index)
    {
        if (index < 0 || index >= Teams.Count || Teams[index].IsWipedOut) return;
        _selected.Clear();
        _selected.Add(Teams[index]);
        RefreshRings();
    }

    public void SelectAll()
    {
        _selected.Clear();
        foreach (var t in Teams.Where(t => !t.IsWipedOut)) _selected.Add(t);
        RefreshRings();
    }

    private void RefreshRings()
    {
        foreach (var team in Teams)
            foreach (var u in team.Members)
                u.SetSelectionRing(_selected.Contains(team) ? team.SelectedRing : team.IdleRing);
    }

    // ---- Input ----

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("select_team_1")) { SelectTeam(0); return; }
        if (e.IsActionPressed("select_team_2")) { SelectTeam(1); return; }
        if (e.IsActionPressed("select_all")) { SelectAll(); return; }

        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                if (mb.Pressed)
                {
                    _mouseDown = true;
                    _dragStart = mb.Position;
                }
                else if (_mouseDown)
                {
                    _mouseDown = false;
                    if (DragRect is Rect2 rect) BoxSelect(rect);
                    else Click(mb.Position);
                    DragRect = null;
                }
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right } rb:
                _holdingFire = rb.Pressed;
                break;

            case InputEventMouseMotion mm when _mouseDown:
                if (mm.Position.DistanceTo(_dragStart) > DragThreshold)
                    DragRect = new Rect2(_dragStart, mm.Position - _dragStart).Abs();
                break;
        }
    }

    private void Click(Vector2 screenPos)
    {
        uint mask = PhysicsLayers.World | PhysicsLayers.Squad | PhysicsLayers.Enemies;
        if (!_camera.Pick(screenPos, mask, out Vector3 point, out GodotObject? hit)) return;

        if (hit is Unit unit && unit.IsAlive)
        {
            if (unit.Faction == Faction.Squad)
            {
                if (TeamOf(unit) is Fireteam team) SelectTeam(Teams.IndexOf(team));
            }
            else
            {
                FocusFire(unit);
            }
            return;
        }

        IssueMove(point);
    }

    private void BoxSelect(Rect2 rect)
    {
        var hitTeams = Teams.Where(t => t.Alive.Any(u =>
            _camera.IsOnScreen(u.CenterMass, out Vector2 s) && rect.HasPoint(s))).ToList();
        if (hitTeams.Count == 0) return;
        _selected.Clear();
        foreach (var t in hitTeams) _selected.Add(t);
        RefreshRings();
    }

    // ---- Orders ----

    public void IssueMove(Vector3 point)
    {
        var units = SelectedSoldiers.ToList();
        if (units.Count == 0) return;

        foreach (var order in _orders)
            foreach (var u in units)
                if (order.Contains(u)) order.Remove(u);

        _orders.Add(new ColumnMovement(units, point));
        FxManager.Current?.OrderMarker(point, MoveColor);
        _camera.Following = true;
    }

    public void IssueMoveAll(Vector3 point)
    {
        SelectAll();
        IssueMove(point);
    }

    private void FocusFire(Unit enemy)
    {
        foreach (var u in SelectedSoldiers)
            if (u.GetNodeOrNull<SoldierBrain>("Brain") is SoldierBrain brain)
                brain.FocusTarget = enemy;
        FxManager.Current?.OrderMarker(enemy.GlobalPosition, AttackColor);
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (var order in _orders) order.Update();
        _orders.RemoveAll(o => o.IsFinished);

        // Drop wiped-out teams from the selection.
        if (_selected.RemoveWhere(t => t.IsWipedOut) > 0 && _selected.Count == 0) SelectAll();

        UpdateForcedFire();
    }

    private void UpdateForcedFire()
    {
        Vector3? aim = null;
        if (_holdingFire)
        {
            Vector2 mouse = GetViewport().GetMousePosition();
            if (_camera.Pick(mouse, PhysicsLayers.World | PhysicsLayers.Enemies, out Vector3 p, out GodotObject? hit))
                aim = hit is Unit u ? u.CenterMass : p + Vector3.Up * 0.9f;
        }

        var selected = new HashSet<Unit>(SelectedSoldiers);
        foreach (var s in Soldiers)
        {
            if (s.GetNodeOrNull<SoldierBrain>("Brain") is not SoldierBrain brain) continue;
            brain.ForcedFirePoint = selected.Contains(s) ? aim : null;
        }
    }
}
