using System.Collections.Generic;
using Godot;
using DisposableHeroes.Squad;
using DisposableHeroes.Units;

namespace DisposableHeroes.UI;

/// <summary>
/// Greybox HUD: fireteam cards with soldiers' health, controls hint, box-select rectangle, end message.
/// Built in code for Milestone 1; it gets the proper Spark UI treatment in the vertical slice.
/// </summary>
public partial class Hud : CanvasLayer
{
    private const string Hint =
        "LMB move  ·  LMB enemy: focus fire  ·  RMB hold: fire at cursor  ·  drag: box select  ·  1 / 2 / TAB teams  ·  " +
        "WASD pan  ·  Q/E rotate  ·  wheel zoom  ·  SPACE follow  ·  F5 restart";

    private SquadController _squad = null!;
    private Control _root = null!;
    private Label _message = null!;
    private Label _fps = null!;
    private ColorRect _dragRect = null!;
    private readonly Dictionary<Fireteam, PanelContainer> _teamPanels = new();
    private readonly Dictionary<Unit, (Label name, ProgressBar hp)> _rows = new();

    public void Bind(SquadController squad)
    {
        _squad = squad;

        _root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var hint = new Label { Text = Hint, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        hint.AddThemeFontSizeOverride("font_size", 13);
        hint.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.75f));
        _root.AddChild(hint);
        hint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        hint.OffsetTop = 8;

        _fps = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _fps.AddThemeFontSizeOverride("font_size", 12);
        _root.AddChild(_fps);
        _fps.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _fps.OffsetLeft = -90;
        _fps.OffsetTop = 30;

        var teamsBox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        teamsBox.AddThemeConstantOverride("separation", 12);
        _root.AddChild(teamsBox);
        teamsBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        teamsBox.GrowVertical = Control.GrowDirection.Begin;
        teamsBox.OffsetLeft = 16;
        teamsBox.OffsetBottom = -16;

        for (int i = 0; i < squad.Teams.Count; i++)
            teamsBox.AddChild(BuildTeamPanel(squad.Teams[i], i));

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
        _root.AddChild(_message);
        _message.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _dragRect = new ColorRect { Color = new Color(1f, 0.85f, 0.3f, 0.15f), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.AddChild(_dragRect);
    }

    private Control BuildTeamPanel(Fireteam team, int index)
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(230, 0) };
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
            var row = new HBoxContainer();
            var name = new Label { Text = u.DisplayName, CustomMinimumSize = new Vector2(110, 0) };
            name.AddThemeFontSizeOverride("font_size", 13);
            var hp = new ProgressBar
            {
                MinValue = 0, MaxValue = u.Health.Max, Value = u.Health.Current,
                ShowPercentage = false, CustomMinimumSize = new Vector2(100, 10),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            row.AddChild(name);
            row.AddChild(hp);
            box.AddChild(row);
            _rows[u] = (name, hp);
        }
        return panel;
    }

    public void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visible = true;
    }

    public override void _Process(double delta)
    {
        if (_squad == null) return;

        foreach (var (team, panel) in _teamPanels)
            panel.SelfModulate = _squad.IsSelected(team) ? Colors.White : new Color(1f, 1f, 1f, 0.45f);

        foreach (var (unit, row) in _rows)
        {
            row.hp.Value = unit.Health.Current;
            if (!unit.IsAlive)
            {
                row.name.Text = $"KIA  {unit.DisplayName}";
                row.name.AddThemeColorOverride("font_color", new Color(0.85f, 0.3f, 0.25f));
            }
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
    }
}
