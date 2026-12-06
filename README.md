# Disposable Heroes

> War is hell. Your government is on a budget.

Arcade squad action from **Bad Ideas Works**: tiny named soldiers, a hostile jungle, brutal pixel gore and an
80s action-movie story. Godot 4.7 + C#.

- Design doc: [docs/DESIGN.md](docs/DESIGN.md)
- Status: **Milestone 1 (greybox foundations)**: navmesh squad movement, two fireteams, hitscan combat,
  basic enemy AI, pooled pixel-particle effects.

## Running
Open the folder in Godot 4.7.2 (.NET build) and press F5, or build with `dotnet build`.

Controls: LMB move · LMB enemy = focus fire · hold RMB = fire at cursor · drag = box select ·
1 / 2 / TAB = select team · WASD pan · Q/E rotate · wheel zoom · Space follow · F5 restart.

Dev switches (after `--` on the Godot command line): `--auto-advance`, `--quit-after=<sec>`,
`--screenshot=<path.png>`, `--screenshot-delay=<sec>`.
