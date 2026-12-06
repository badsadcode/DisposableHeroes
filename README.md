# Disposable Heroes

> War is hell. Your government is on a budget.

Arcade squad action from **Bad Ideas Works**: tiny named soldiers, a hostile jungle, brutal pixel gore and an
80s action-movie story. Godot 4.7 + C#.

- Design doc: [docs/DESIGN.md](docs/DESIGN.md)
- Status: **Milestone 2 (the 30-second loop)**, on top of M1's navmesh squad movement, fireteams and pooled FX:
  - jungle foliage that blocks sight (not movement), soaks and passes bullets, and gets shot to pieces
  - firing reveals you; fog of war hides enemies your soldiers can't see
  - cover points with real protection, suppression and PINNED soldiers
  - enemies that take cover, flank, and hose down your last known position
  - feedback: hit-stop on kills, damage-direction markers, x-ray silhouettes, placeholder synth audio

## Running
Open the folder in Godot 4.7.2 (.NET build) and press F5, or build with `dotnet build`.

Controls: LMB move (tap = go there, hold = steer) · hold RMB = fire where you point (also while moving) ·
1 / 2 / TAB = select team (or click the HUD cards) · Shift+click / Shift+drag = select ·
WASD pan · Q/E rotate · wheel zoom · Space follow · F5 restart.
The team you control fires only when you fire; the other team returns fire on its own.
Move right next to a wall, rocks or sandbags (the ring turns **green**) and the squad lines up behind it on that
side instead of forming a wedge.

Difficulty: **Normal** by default (enemies drop in ~3 hits, your soldiers take ~7). For **Hardcore** (symmetric:
~5 hits both ways), launch with `-- --hardcore`:

```powershell
& "D:\GODOT472\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path . -- --hardcore
```

Dev switches (after `--` on the Godot command line): `--hardcore`, `--auto-advance`, `--steer-test`,
`--quit-after=<sec>`, `--screenshot=<path.png>`, `--screenshot-delay=<sec>`.
