using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using DisposableHeroes.Combat;
using DisposableHeroes.Core;
using DisposableHeroes.Fx;
using DisposableHeroes.Levels;
using DisposableHeroes.Squad;
using DisposableHeroes.UI;
using DisposableHeroes.Units;
using DisposableHeroes.World;

namespace DisposableHeroes.Missions;

/// <summary>
/// Runs one mission: loads the level, spawns squad and enemies, wires camera/controls/HUD,
/// and decides win or loss. Milestone 1 rule: kill every enemy to win; lose the whole squad to lose.
/// Objectives become placeable components in later milestones.
/// </summary>
public partial class Mission : Node3D
{
    [Export] public PackedScene LevelScene { get; set; } = null!;
    [Export] public PackedScene SoldierScene { get; set; } = null!;
    [Export] public PackedScene EnemyScene { get; set; } = null!;
    [Export] public int SquadSize { get; set; } = 6;

    public event Action? RestartRequested;

    private Level _level = null!;
    private TacticalCamera _camera = null!;
    private SquadController _squad = null!;
    private Hud _hud = null!;
    private readonly List<Unit> _soldiers = new();
    private readonly List<Unit> _enemies = new();
    private bool _ended;
    private float _time;
    private bool _devAdvanced, _devShotTaken;
    private int _hitsTakenBySquad, _hitsTakenByEnemies;

    public override void _Ready()
    {
        _camera = GetNode<TacticalCamera>("Camera");
        _squad = GetNode<SquadController>("Squad");
        _hud = GetNode<Hud>("Hud");

        CombatStats.Reset();
        _level = LevelScene.Instantiate<Level>();
        AddChild(_level);
        MoveChild(_level, 0);
        _level.Prepare();

        SpawnSquad();
        if (!DevOptions.NoEnemies) SpawnEnemies();

        _squad.Setup(_soldiers, _camera);
        GetNode<FogOfWar>("FogOfWar").Track(_soldiers, _enemies);
        GetNode<FeedbackDirector>("Feedback").Camera = _camera;
        _camera.MapHalfExtent = _level.HalfExtent - 4f;
        _camera.FollowTarget = _squad.SelectedCentroid;
        _camera.SnapTo(_level.SquadSpawn);
        _hud.Bind(_squad, _camera);
        ExplosionFx.Prewarm();

        EventBus.Instance.UnitDied += OnUnitDied;
        EventBus.Instance.UnitDamaged += OnUnitDamaged;
        GD.Print($"[DH] Mission started: {_soldiers.Count} soldiers vs {_enemies.Count} enemies ({Difficulty.Current})");
    }

    public override void _ExitTree()
    {
        if (EventBus.Instance == null) return;
        EventBus.Instance.UnitDied -= OnUnitDied;
        EventBus.Instance.UnitDamaged -= OnUnitDamaged;
    }

    private void SpawnSquad()
    {
        var names = NameGenerator.Pick(SquadSize);
        for (int i = 0; i < SquadSize; i++)
        {
            var s = SoldierScene.Instantiate<Unit>();
            s.DisplayName = names[i];
            s.Name = $"Soldier_{names[i]}";
            Vector3 offset = new((i % 2 == 0 ? -1f : 1f) * 0.9f, 0f, (i / 2) * 1.6f);
            s.Position = _level.SquadSpawn + offset;
            AddChild(s);
            s.Rotation = new Vector3(0f, 0f, 0f); // face north (-Z), toward the enemy
            _soldiers.Add(s);
        }
    }

    private void SpawnEnemies()
    {
        int n = 0;
        foreach (var spawn in _level.EnemySpawns)
        {
            var e = EnemyScene.Instantiate<Unit>();
            e.DisplayName = $"Junta #{++n}";
            e.Name = $"Enemy_{n}";
            e.Position = spawn.Position;
            AddChild(e);
            e.Rotation = new Vector3(0f, (float)GD.RandRange(0.0, Mathf.Tau), 0f);
            e.GetNode<EnemyBrain>("Brain").SetPatrol(spawn.Patrol);
            _enemies.Add(e);
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("restart_mission"))
            RestartRequested?.Invoke();
    }

    private void OnUnitDamaged(Unit unit, DamageInfo info)
    {
        if (unit.Faction == Faction.Squad) _hitsTakenBySquad++;
        else _hitsTakenByEnemies++;
    }

    private void OnUnitDied(Unit unit, DamageInfo info)
    {
        string killer = info.Source is Unit u ? u.DisplayName : "?";
        GD.Print($"[DH] {_time:0.0}s  {unit.DisplayName} ({unit.Faction}) killed by {killer}");

        if (_ended) return;
        if (_enemies.All(x => !x.IsAlive)) End(victory: true);
        else if (_soldiers.All(x => !x.IsAlive)) End(victory: false);
    }

    private void End(bool victory)
    {
        _ended = true;
        int survivors = _soldiers.Count(s => s.IsAlive);
        _hud.ShowMessage(victory
            ? $"AREA CLEAR\n{survivors}/{_soldiers.Count} soldiers made it.   [F5] restart"
            : "SQUAD WIPED OUT\nHQ is already drafting the invoice.   [F5] restart");
        GD.Print($"[DH] Mission {(victory ? "WON" : "LOST")} at {_time:0.0}s, survivors {survivors}/{_soldiers.Count}");
    }

    private readonly List<float> _frameMs = new();

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_time > 3f) _frameMs.Add((float)delta * 1000f); // perf probe for dev runs (skips loading)
        RunDevHooks();
    }

    private float _steerClock;
    private bool _steerDone;

    /// <summary>--steer-test: from 0.5 s to 6.5 s, sweep the move goal along an arc west of the landing zone, then stop.</summary>
    private void RunSteerTest(float dt)
    {
        if (_steerDone || _time < 0.5f) return;
        Vector3 Arc(float t) => _level.SquadSpawn + new Vector3(-Mathf.Sin(t * Mathf.Pi) * 14f, 0f, -t * 18f);
        if (_steerClock == 0f) _squad.BeginSteer(Arc(0.05f));
        _steerClock += dt;
        float t = Mathf.Min(1f, _steerClock / 6f);
        _squad.SteerTo(Arc(t));
        if (t >= 1f)
        {
            _steerDone = true;
            GD.Print($"[DH] Steer test: goal {Arc(1f)} released at {_time:0.0}s");
        }
    }

    private bool _orderIssued, _orderReported;

    /// <summary>
    /// --order-test: at 2.5 s (cover points exist by then) send the whole squad somewhere tricky; at 12 s report
    /// who ended up on the right side. "hut": into the west hut through its south doorway.
    /// "wall": just behind the long wall, on the squad's side (south).
    /// </summary>
    private void RunOrderTest()
    {
        if (!_orderIssued && _time > 2.5f)
        {
            _orderIssued = true;
            Vector3 target = DevOptions.OrderTest == "hut" ? new Vector3(-6f, 0f, -2f) : new Vector3(-2f, 0f, 17.5f);
            _squad.IssueMoveAll(target);
            GD.Print($"[DH] Order test '{DevOptions.OrderTest}': move to {target}");
        }
        if (_orderReported || _time < 12f) return;
        _orderReported = true;
        int ok = 0;
        foreach (var s in _soldiers)
        {
            Vector3 p = s.GlobalPosition;
            bool good = DevOptions.OrderTest == "hut"
                ? p.X > -8.85f && p.X < -3.15f && p.Z > -4.35f && p.Z < 0.35f   // inside the hut walls
                : p.Z > 16.3f && p.Z < 21f;                                      // south of the wall, close to it
            if (good) ok++;
            GD.Print($"[DH]   {s.DisplayName,-12} ({p.X:0.0}, {p.Z:0.0}) {(good ? "OK" : "WRONG SIDE / TOO FAR")} {(s.HasDestination ? "(still moving)" : "")}");
        }
        GD.Print($"[DH] Order test '{DevOptions.OrderTest}': {ok}/{_soldiers.Count} where they should be");
    }

    private bool _blastDone;
    private float _worstFrameMs, _frameSum; private int _frameCount;

    private void RunBlastTest()
    {
        // Frame-time probe over the blast window (2.4 s - 7 s): what the player feels, not an average.
        if (_time > 2.4f && _time < 7f)
        {
            float ms = (float)GetProcessDeltaTime() * 1000f;
            _worstFrameMs = Mathf.Max(_worstFrameMs, ms);
            _frameSum += ms;
            _frameCount++;
        }
        if (_time >= 7f && _frameCount > 0)
        {
            GD.Print($"[DH] Blast window frames: worst {_worstFrameMs:0.0} ms, average {_frameSum / _frameCount:0.0} ms over {_frameCount} frames");
            _frameCount = 0;
        }
        if (_blastDone) return;
        if (DevOptions.BlastTest == "grenade" && _time > 2.5f)
        {
            _blastDone = true;
            var s = _soldiers[0];
            Vector3 from = s.GlobalPosition + Vector3.Up * 1.5f;
            _squad.ThrowGrenade(s, from, s.GlobalPosition + new Vector3(0f, 0.15f, -14f));
            _camera.Following = false;
            _camera.SnapTo(s.GlobalPosition + new Vector3(0f, 0f, -9f));
            GD.Print("[DH] Blast test: grenade thrown");
        }
        else if (DevOptions.BlastTest == "barrels" && _time > 3f)
        {
            _blastDone = true;
            _camera.Following = false;
            _camera.SnapTo(new Vector3(0f, 0f, -3f));
            Explosions.Detonate(this, new Vector3(-1f, 0.6f, -4.5f), Explosions.Barrel, null);
            GD.Print("[DH] Blast test: barrel detonated");
        }
    }

    private void RunDevHooks()
    {
        if (DevOptions.BlastTest != null) RunBlastTest();
        if (DevOptions.OrderTest != null) RunOrderTest();
        if (DevOptions.SteerTest) RunSteerTest((float)GetProcessDeltaTime());
        if (DevOptions.SteerTest && _steerDone && _time > 12f && !_devShotTaken && DevOptions.ScreenshotPath == null)
        {
            _devShotTaken = true;
            Vector3 goal = _level.SquadSpawn + new Vector3(0f, 0f, -18f);
            foreach (var s in _soldiers)
                GD.Print($"[DH]   {s.DisplayName,-12} {(s.IsAlive ? "alive" : "dead ")} {s.GlobalPosition.DistanceTo(goal):0.0} m from goal, moving={s.HasDestination}");
        }
        if (DevOptions.AutoAdvance && !_devAdvanced && _time > 0.5f && _level.DevAdvanceTarget is Vector3 target)
        {
            _devAdvanced = true;
            _squad.DevEveryoneAutoFires = true;
            _squad.IssueMoveAll(target);
        }

        if (DevOptions.ScreenshotPath is string path && !_devShotTaken && _time > DevOptions.ScreenshotDelay)
        {
            _devShotTaken = true;
            var img = GetViewport().GetTexture().GetImage();
            img.SavePng(path);
            GD.Print($"[DH] Screenshot saved: {path}");
            if (DevOptions.QuitAfter < 0f) QuitWithSummary();
        }

        if (DevOptions.QuitAfter > 0f && _time > DevOptions.QuitAfter)
            QuitWithSummary();
    }

    private void QuitWithSummary()
    {
        GD.Print($"[DH] Summary at {_time:0.0}s: soldiers alive {_soldiers.Count(s => s.IsAlive)}/{_soldiers.Count}, " +
                 $"enemies alive {_enemies.Count(e => e.IsAlive)}/{_enemies.Count}, " +
                 $"hits taken: squad {_hitsTakenBySquad}, enemies {_hitsTakenByEnemies}");
        GD.Print($"[DH] Stats: {CombatStats.Summary()}");
        if (_frameMs.Count > 0)
        {
            _frameMs.Sort();
            float avg = _frameMs.Sum() / _frameMs.Count;
            float p99 = _frameMs[(int)(_frameMs.Count * 0.99f)];
            GD.Print($"[DH] Frames: avg {avg:0.0} ms ({1000f / avg:0} fps), 1% low {1000f / p99:0} fps, worst {_frameMs[^1]:0.0} ms, {_frameMs.Count} frames");
        }
        GetTree().Quit();
    }
}
