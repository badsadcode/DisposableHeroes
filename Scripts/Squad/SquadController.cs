using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Squad;

/// <summary>
/// Turns player input into squad orders. One button moves, one button shoots:
///   LMB tap: move selected teams there (column, then wedge)
///   LMB hold: steer: the column keeps heading for the cursor while the button is down
///   RMB hold: selected soldiers fire where the cursor points (works while moving)
///   G hold: aim a grenade (arc + blast radius, red if squadmates are in it); release: throw
///   Selection: 1 / 2 / TAB, the HUD team cards, Shift+click a soldier (adds his team), Shift+drag a box
/// The team you're controlling only shoots when you fire; the other team returns fire on its own.
/// (Playtest history: RTS-style select/command split and Ctrl-to-fire felt overcomplicated.)
/// </summary>
public partial class SquadController : Node3D
{
    private const float DragThreshold = 10f;
    private const float SteerInterval = 0.12f;     // how often a held move button updates the goal
    private const float SteerMinChange = 0.8f;     // metres the cursor must move before the goal changes
    private static readonly Color MoveColor = new(0.95f, 0.85f, 0.35f);
    private static readonly Color CoverColor = new(0.35f, 1f, 0.45f);   // "they'll hide behind that"

    public List<Fireteam> Teams { get; } = new();
    public List<Unit> Soldiers { get; } = new();

    /// <summary>Screen-space drag rectangle while box-selecting, for the HUD to draw.</summary>
    public Rect2? DragRect { get; private set; }

    private readonly HashSet<Fireteam> _selected = new();
    private readonly List<ColumnMovement> _orders = new();
    private TacticalCamera _camera = null!;
    private bool _selectGesture;   // Shift+LMB: selecting, not moving
    private Vector2 _dragStart;
    private bool _steering;        // LMB held: moving toward the cursor
    private ColumnMovement? _steeredOrder;
    private Vector3 _lastSteerGoal;
    private float _steerTimer;
    private bool _holdingFire;

    /// <summary>Dev/test only: every soldier fires on his own (stands in for a player holding fire in headless runs).</summary>
    public bool DevEveryoneAutoFires { get; set; }

    /// <summary>Squad-wide grenade supply. Found, not bought (pickups come later).</summary>
    public int Grenades { get; private set; } = 6;

    private bool _aimingGrenade;
    private GrenadeAim _grenadeAim = null!;

    public override void _Ready()
    {
        _grenadeAim = new GrenadeAim { Name = "GrenadeAim" };
        AddChild(_grenadeAim);
    }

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

        // G: hold to aim (arc + blast radius), release to throw.
        if (e.IsActionPressed("throw_grenade")) { _aimingGrenade = Grenades > 0; return; }
        if (e.IsActionReleased("throw_grenade"))
        {
            if (_aimingGrenade) ThrowGrenadeAtCursor();
            _aimingGrenade = false;
            _grenadeAim.Hide();
            return;
        }

        switch (e)
        {
            // LMB: move. Tap = go there; hold = keep steering toward the cursor.
            // Shift+LMB is the selection gesture instead (click a soldier, or drag a box).
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mb:
                if (mb.Pressed)
                {
                    _selectGesture = mb.ShiftPressed;
                    _dragStart = mb.Position;
                    if (!_selectGesture) StartSteering(mb.Position);
                }
                else if (_selectGesture)
                {
                    _selectGesture = false;
                    if (DragRect is Rect2 rect) BoxSelect(rect);
                    else ClickSelect(mb.Position);
                    DragRect = null;
                }
                else
                {
                    _steering = false;
                }
                break;

            // RMB: fire while held.
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } rb:
                _holdingFire = rb.Pressed;
                break;

            case InputEventMouseMotion mm when _selectGesture:
                if (mm.Position.DistanceTo(_dragStart) > DragThreshold)
                    DragRect = new Rect2(_dragStart, mm.Position - _dragStart).Abs();
                break;
        }
    }

    /// <summary>Adds the clicked soldier's team to the selection.</summary>
    private void ClickSelect(Vector2 screenPos)
    {
        if (!_camera.Pick(screenPos, PhysicsLayers.World | PhysicsLayers.Squad, out _, out GodotObject? hit)) return;
        if (hit is not Unit { IsAlive: true, Faction: Faction.Squad } unit || TeamOf(unit) is not Fireteam team) return;
        _selected.Add(team);
        RefreshRings();
    }

    /// <summary>Selects every team with a living soldier inside the box (replaces the selection).</summary>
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

    private bool GroundUnderCursor(Vector2 screenPos, out Vector3 point) =>
        _camera.Pick(screenPos, PhysicsLayers.World, out point, out _);

    private void StartSteering(Vector2 screenPos)
    {
        if (GroundUnderCursor(screenPos, out Vector3 point)) BeginSteer(point, followMouse: true);
    }

    /// <summary>
    /// Starts a move that can then be steered with <see cref="SteerTo"/>. With <paramref name="followMouse"/>
    /// the goal tracks the cursor until the move button is released (dev tests steer by hand instead).
    /// </summary>
    public void BeginSteer(Vector3 point, bool followMouse = false)
    {
        _steeredOrder = IssueMove(point);
        _steering = followMouse && _steeredOrder != null;
        _lastSteerGoal = point;
        _steerTimer = SteerInterval;
    }

    /// <summary>Points the steered column at a new goal (ignores tiny changes).</summary>
    public void SteerTo(Vector3 point)
    {
        if (point.DistanceTo(_lastSteerGoal) < SteerMinChange) return;
        _lastSteerGoal = point;
        // The column finished (everyone arrived) while the button was still down: start a fresh one.
        if (_steeredOrder == null || _steeredOrder.IsFinished) _steeredOrder = IssueMove(point, marker: false);
        else _steeredOrder.Redirect(point);
    }

    /// <summary>While the move button is held, keep pointing the same column at the cursor.</summary>
    private void UpdateSteering(float dt)
    {
        if (!_steering) return;
        _steerTimer -= dt;
        if (_steerTimer > 0f) return;
        _steerTimer = SteerInterval;

        if (GroundUnderCursor(GetViewport().GetMousePosition(), out Vector3 point)) SteerTo(point);
    }

    /// <summary>Sends the selected soldiers to <paramref name="point"/> as one column. Returns the order, or null if nobody is selected.</summary>
    public ColumnMovement? IssueMove(Vector3 point, bool marker = true)
    {
        var units = SelectedSoldiers.ToList();
        if (units.Count == 0) return null;

        foreach (var order in _orders)
            foreach (var u in units)
                if (order.Contains(u)) order.Remove(u);

        var column = new ColumnMovement(units, point);
        _orders.Add(column);
        if (marker) FxManager.Current?.OrderMarker(point, column.TakingCover ? CoverColor : MoveColor);
        _camera.Following = true;
        return column;
    }

    public void IssueMoveAll(Vector3 point)
    {
        SelectAll();
        IssueMove(point);
    }
    public override void _Process(double delta)
    {
        if (!_aimingGrenade) return;
        if (GrenadeThrow(out Unit thrower, out Vector3 from, out Vector3 target))
            _grenadeAim.Show(from, target, Explosions.Grenade.Radius, Soldiers);
        else
            _grenadeAim.Hide();
    }

    /// <summary>Works out who throws (the selected soldier nearest the target) and where it lands.</summary>
    private bool GrenadeThrow(out Unit thrower, out Vector3 from, out Vector3 target)
    {
        thrower = null!;
        from = target = Vector3.Zero;
        if (!_camera.Pick(GetViewport().GetMousePosition(), PhysicsLayers.World | PhysicsLayers.Enemies, out Vector3 aim, out _))
            return false;
        Unit? best = null;
        float bestD = float.MaxValue;
        foreach (var u in SelectedSoldiers)
        {
            float d = u.GlobalPosition.DistanceSquaredTo(aim);
            if (d < bestD) { bestD = d; best = u; }
        }
        if (best == null) return false;
        thrower = best;
        from = best.GlobalPosition + Vector3.Up * 1.5f;
        target = Grenade.ClampTarget(from, new Vector3(aim.X, aim.Y + 0.15f, aim.Z));
        return true;
    }

    /// <summary>Throws one grenade along the previewed arc.</summary>
    public bool ThrowGrenade(Unit thrower, Vector3 from, Vector3 target)
    {
        if (Grenades <= 0 || !thrower.IsAlive) return false;
        Grenades--;
        CombatStats.GrenadesThrown++;
        var g = new Grenade { Velocity = Grenade.LaunchVelocity(from, target), Thrower = thrower };
        GetParent().AddChild(g);
        g.GlobalPosition = from;
        return true;
    }

    private void ThrowGrenadeAtCursor()
    {
        if (GrenadeThrow(out Unit thrower, out Vector3 from, out Vector3 target))
            ThrowGrenade(thrower, from, target);
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdateSteering((float)delta);

        foreach (var order in _orders) order.Update();
        _orders.RemoveAll(o => o.IsFinished);

        // Drop wiped-out teams from the selection.
        if (_selected.RemoveWhere(t => t.IsWipedOut) > 0 && _selected.Count == 0) SelectAll();

        UpdateFire();
    }

    /// <summary>Selected soldiers fire where the player points (only while RMB is held); the rest fend for themselves.</summary>
    private void UpdateFire()
    {
        Vector3? aim = null;
        if (_holdingFire)
        {
            Vector2 mouse = GetViewport().GetMousePosition();
            if (_camera.Pick(mouse, PhysicsLayers.World | PhysicsLayers.Enemies, out Vector3 p, out GodotObject? hit))
                aim = hit is Unit { VisibleToPlayer: true } u ? u.CenterMass : p + Vector3.Up * 0.9f;
        }

        var selected = new HashSet<Unit>(SelectedSoldiers);
        foreach (var s in Soldiers)
        {
            if (s.GetNodeOrNull<SoldierBrain>("Brain") is not SoldierBrain brain) continue;
            bool controlled = selected.Contains(s);
            brain.ForcedFirePoint = controlled ? aim : null;
            brain.AutoFire = !controlled || DevEveryoneAutoFires;
        }
    }
}