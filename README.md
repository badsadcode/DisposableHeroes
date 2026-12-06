# Disposable Heroes

> War is hell. Your government is on a budget.

Arcade squad action from **Bad Ideas Works**: tiny named soldiers, a hostile jungle, brutal pixel gore and an
80s action-movie story. Godot 4.7 + C#.

- Design doc: [docs/DESIGN.md](docs/DESIGN.md)
- Status: **Milestone 3 (spectacle)**, on top of M1's squad movement and M2's jungle/sight/cover combat:
  - lighting: SDFGI global illumination, volumetric fog, AgX tonemapping, SSAO/SSIL; chibis finished like
    painted miniatures (rim light, satin clearcoat, subsurface skin)
  - ground: Spark's grass/dirt/litter textures in patches, with a paint mask that keeps every blood stain and
    scorch mark for the whole mission
  - jungle: wind-swayed ferns and bushes, a grass carpet, palm trees, faceted rocks
  - grenades (G) with an arc and blast-radius preview; layered explosions (flash, fireball, shockwave, smoke,
    dust, debris, embers, scorch); explosive fuel drums that chain
  - destructible hut walls: plank debris, navmesh and cover rebuilt after
  - blood spatter on walls behind whoever gets hit
- Earlier: navmesh squad movement and fireteams (M1); foliage that blocks sight, fog of war, cover, suppression,
  flanking enemies, hit feedback (M2).

## Running
Open the folder in Godot 4.7.2 (.NET build) and press F5, or build with `dotnet build`.

Controls: LMB move (tap = go there, hold = steer) · hold RMB = fire where you point (also while moving) ·
hold G = aim a grenade, release = throw · 1 / 2 / TAB = select team (or click the HUD cards) ·
Shift+click / Shift+drag = select · WASD pan · Q/E rotate · wheel zoom · Space follow · F5 restart.
The team you control fires only when you fire; the other team returns fire on its own.
Move right next to a wall, rocks or sandbags (the ring turns **green**) and the squad lines up behind it on that
side instead of forming a wedge. The grenade blast ring turns **red** when your own men are inside it.

Difficulty: **Normal** by default (enemies drop in ~3 hits, your soldiers take ~7). For **Hardcore** (symmetric:
~5 hits both ways), launch with `-- --hardcore`. Slower GPU: add `--low-gfx` (no GI, no volumetric fog).

```powershell
& "D:\GODOT472\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path . -- --hardcore
```

Dev switches (after `--` on the Godot command line): `--hardcore`, `--low-gfx`, `--auto-advance`, `--no-enemies`,
`--steer-test`, `--order-test=hut|wall`, `--blast-test=grenade|barrels`, `--quit-after=<sec>`,
`--screenshot=<path.png>`, `--screenshot-delay=<sec>`. Timed runs print a combat summary and frame times.

Textures: `Assets/Textures` (Spark's texture pack, see its README).
