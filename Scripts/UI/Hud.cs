using System.Collections.Generic;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Squad;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.UI;

/// <summary>
/// Greybox HUD: fireteam cards (health, hit flash, PINNED), controls hint, box-select rectangle,
/// damage-direction markers and the end message.
/// Built in code for now; it gets the proper Spark UI treatment in the vertical slice.
/// </summary>
public partial class Hud : CanvasLayer
{
    private const string Hint =
        "LMB move (hold to steer)  ·  RMB hold: fire  ·  G hold: aim grenade, release: throw  ·  1 / 2 / TAB teams  ·  SHIFT+click / drag: select  ·  " +
        "WASD pan  ·  Q/E rotate  ·  wheel zoom  ·  SPACE follow  ·  F5 restart";

    private static readonly Color NormalName = new(0.92f, 0.92f, 0.88f);
    private static readonly Color HitName = new(1f, 0.25f, 0.2f);
    private static readonly Color DeadName = new(0.85f, 0.3f, 0.25f);

    private sealed class Row
    {
        public Label Name = null!;
        public ProgressBar Hp = null!;
        public Label Status = null!;
        public float Flash;
    }

    private SquadController _squad = null!;
    private DamageIndicators _indicators = null!;
    private Label _message = null!;
    private Label _fps = null!;
    private Label _grenades = null!;
    private ColorRect _dragRect = null!;
    private readonly Dictionary<Fireteam, PanelContainer> _teamPanels = new();
    private readonly Dictionary<Unit, Row> _rows = new();

    public void Bind(SquadController squad, TacticalCamera camera)
    {
        _squad = squad;

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _indicators = new DamageIndicators { Camera = camera, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_indicators);
        _indicators.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var hint = new Label { Text = Hint, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        hint.AddThemeFontSizeOverride("font_size", 13);
        hint.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.75f));
        root.AddChild(hint);
        hint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        hint.OffsetTop = 8;

        _fps = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _fps.AddThemeFontSizeOverride("font_size", 12);
        root.AddChild(_fps);
        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _fps.OffsetLeft = -90;
        _fps.OffsetTop = 30;

        var teamsBox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        teamsBox.AddThemeConstantOverride("separation", 12);
        root.AddChild(teamsBox);
        teamsBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        teamsBox.GrowVertical = Control.GrowDirection.Begin;
        teamsBox.OffsetLeft = 16;
        teamsBox.OffsetBottom = -16;

        for (int i = 0; i < squad.Teams.Count; i++)
            teamsBox.AddChild(BuildTeamPanel(squad.Teams[i], i));

        var supplies = new PanelContainer();
        _grenades = new Label();
        _grenades.AddThemeFontSizeOverride("font_size", 16);
        _grenades.AddThemeColorOverride("font_color", new Color(1f, 0.75f, 0.25f));
        supplies.AddChild(_grenades);
        teamsBox.AddChild(supplies);

        _message = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _message.AddThemeFontSizeOverride("font_size", 34);
        _message.AddThemeColorOverride("font_outline_color", Colors.Black);
        _message.AddThemeConstantOverride("outline_size", 8);
        root.AddChild(_message);
        _message.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dragRect = new ColorRect { Color = new Color(1f, 0.85f, 0.3f, 0.15f), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_dragRect);

        EventBus.Instance.UnitDamaged += OnUnitDamaged;
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance != null) EventBus.Instance.UnitDamaged -= OnUnitDamaged;
    }

    private Control BuildTeamPanel(Fireteam team, int index)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(270, 0) };
        _teamPanels[team] = panel;

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        panel.AddChild(box);

        var header = new Button { Text = $"[{index + 1}] {team.Name}", Flat = true, Alignment = HorizontalAlignment.Left };
        header.AddThemeColorOverride("font_color", team.Color);
        header.Pressed += () => _squad.SelectTeam(index);
        box.AddChild(header);

        foreach (var u in team.Members)
        {
            var line = new HBoxContainer();
            var row = new Row
            {
                Name = new Label { Text = u.DisplayName, CustomMinimumSize = new Vector2(105, 0) },
                Hp = new ProgressBar
                {
                    MinValue = 0, MaxValue = u.Health.Max, Value = u.Health.Current,
                    ShowPercentage = false, CustomMinimumSize = new Vector2(90, 10),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                },
                Status = new Label { CustomMinimumSize = new Vector2(55, 0) }
            };
            row.Name.AddThemeFontSizeOverride("font_size", 13);
            row.Status.AddThemeFontSizeOverride("font_size", 11);
            row.Status.AddThemeColorOverride("font_color", new Color(1f, 0.75f, 0.2f));
            line.AddChild(row.Name);
            line.AddChild(row.Hp);
            line.AddChild(row.Status);
            box.AddChild(line);
            _rows[u] = row;
        }
        return panel;
    }

    private void OnUnitDamaged(Unit unit, DamageInfo info)
    {
        if (unit.Faction != Faction.Squad) return;
        if (_rows.TryGetValue(unit, out var row)) row.Flash = 0.35f;
        if (info.Source is Unit attacker)
            _indicators.Add(attacker.GlobalPosition);
    }

    public void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visible = true;
    }

    public override void _Process(double delta)
    {
        if (_squad == null) return;
        float dt = (float)delta;

        foreach (var (team, panel) in _teamPanels)
            panel.SelfModulate = _squad.IsSelected(team) ? Colors.White : new Color(1f, 1f, 1f, 0.45f);

        foreach (var (unit, row) in _rows)
        {
            row.Hp.Value = unit.Health.Current;
            if (!unit.IsAlive)
            {
                row.Name.Text = $"KIA  {unit.DisplayName}";
                row.Name.AddThemeColorOverride("font_color", DeadName);
                row.Status.Text = "";
                continue;
            }
            row.Flash = Mathf.Max(0f, row.Flash - dt);
            row.Name.AddThemeColorOverride("font_color", row.Flash > 0f ? HitName : NormalName);
            row.Status.Text = unit.IsPinned ? "PINNED" : unit.Weapon.IsReloading ? "reload" : "";
        }

        if (_squad.DragRect is Rect2 r)
        {
            _dragRect.Visible = true;
            _dragRect.Position = r.Position;
            _dragRect.Size = r.Size;
        }
        else
        {
            _dragRect.Visible = false;
        }

        _fps.Text = $"{Engine.GetFramesPerSecond()} FPS";
        _grenades.Text = $"[G] GRENADES x{_squad.Grenades}";
    }
}

/// <summary>
/// Red markers showing where incoming fire came from: a bracket on the shooter's position if it's on screen,
/// an arrow at the screen edge if it isn't. Each fades out after a moment.
/// </summary>
public partial class DamageIndicators : Control
{
    private const float Lifetime = 1.4f;
    private const float EdgeMargin = 40f;
    private const float MergeDistance = 3f;

    public TacticalCamera Camera { get; set; } = null!;

    private readonly List<(Vector3 pos, float age)> _marks = new();

    public void Add(Vector3 worldPos)
    {
        // One marker per shooter position: refresh instead of stacking.
        for (int i = 0; i < _marks.Count; i++)
        {
            if (_marks[i].pos.DistanceTo(worldPos) < MergeDistance)
            {
                _marks[i] = (worldPos, 0f);
                return;
            }
        }
        _marks.Add((worldPos, 0f));
    }

    public override void _Process(double delta)
    {
        for (int i = _marks.Count - 1; i >= 0; i--)
        {
            var m = _marks[i];
            m.age += (float)delta;
            if (m.age > Lifetime) _marks.RemoveAt(i);
            else _marks[i] = m;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 size = Size;
        Vector2 center = size * 0.5f;
        var bounds = new Rect2(Vector2.One * EdgeMargin, size - Vector2.One * EdgeMargin * 2f);

        foreach (var (pos, age) in _marks)
        {
            float alpha = 1f - age / Lifetime;
            var color = new Color(1f, 0.15f, 0.1f, alpha);
            bool behind = Camera.Camera.IsPositionBehind(pos);
            Vector2 screen = Camera.Camera.UnprojectPosition(pos + Vector3.Up);

            if (!behind && bounds.HasPoint(screen))
            {
                // On screen: corner brackets around the shooter.
                const float s = 16f, l = 7f;
                foreach (var (cx, cy) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                {
                    Vector2 c = screen + new Vector2(cx * s, cy * s);
                    DrawLine(c, c - new Vector2(cx * l, 0f), color, 3f);
                    DrawLine(c, c - new Vector2(0f, cy * l), color, 3f);
                }
                continue;
            }

            // Off screen: arrow on the edge, pointing at the shooter.
            Vector2 dir = (behind ? center - screen : screen - center).Normalized();
            if (dir == Vector2.Zero) dir = Vector2.Up;
            float tx = dir.X != 0f ? (bounds.Size.X * 0.5f) / Mathf.Abs(dir.X) : float.MaxValue;
            float ty = dir.Y != 0f ? (bounds.Size.Y * 0.5f) / Mathf.Abs(dir.Y) : float.MaxValue;
            Vector2 tip = center + dir * Mathf.Min(tx, ty);
            Vector2 side = new(-dir.Y, dir.X);
            DrawColoredPolygon(new[] { tip, tip - dir * 22f + side * 11f, tip - dir * 22f - side * 11f }, color);
        }
    }
}
