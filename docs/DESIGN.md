# DISPOSABLE HEROES — Remake Design Document (v2)

**Bad Ideas Works | Arcade squad action | PC / Windows | Godot 4.7 + C#**

> War is hell. Your government is on a budget.

This document replaces the original GDD (`E:\AntiGrav\DisposableHeroes\docs\Disposable_Heroes.md`) as the
source of truth for the remake. The original had a good feel: it was challenging and satisfying to shoot. But it
was built as features glued together. The remake keeps the feel and rebuilds everything around **one idea,
one art direction and one continuous story**.

Originality rule (unchanged): this is a spiritual successor to a genre, not a copy of any game. Our own
characters, story, setting, levels, music and art.

---

## 1. The core feeling

**A handful of tiny, named, fragile people against a hostile, living world. Every death stings, and it is
also darkly funny.**

Three pillars. Every feature must serve at least one of them, or it gets cut:

| Pillar | Means | Player should feel |
| --- | --- | --- |
| **Fragility** | Short time-to-kill both ways, ambushes, real consequences | "One mistake and Rodriguez is gone." |
| **Attachment** | Named soldiers who persist, improve and are remembered | "Not Rodriguez. He survived the river." |
| **Spectacle** | Lighting, gore, explosions, destruction, aftermath | "Look what we did to that village." |

The tone is the joke underneath it all: the soldiers are **disposable** to the people who sent them,
and the player is the only one who cares.

---

## 2. Core loops

**30 seconds: spot → position → shoot → survive.**
Move the squad through dense cover, find the enemy before they find you, commit to a firefight, clean up.

**One mission (5–12 minutes):** brief radio intro → push through 2–4 encounters → objective → extraction or
handover to the next mission's starting point. Short, dense and handcrafted.

**Campaign:** mission → debrief (the dead, the promoted, the bill) → barracks (recruit, promote, assign
fireteams) → next mission, which **starts where the previous one ended**.

---

## 3. Combat

### 3.1 Lethality
- Two difficulties. **Normal** (default): enemies drop in ~3 rifle hits, squad soldiers survive ~7.
  **Hardcore**: symmetric, ~5 hits both ways (0.5–1.0 s of sustained fire). Playtest: with symmetric numbers, enemies
  in cover felt like bullet sponges while the squad melted, so symmetric became the hardcore option.
- Both sides see exactly as far (one shared sight range, also used by fog of war): nobody can be shot by an enemy
  they can't see or shoot back at.
- Cover only protects when the obstacle is physically between shooter and target.
- Rifles never reload (bottomless magazine): hold fire and the squad keeps shooting. Reloads are reserved for
  heavy weapons, with a visible indicator.
- No regenerating health. Medkits are rare and placed on purpose.
- Explosions are the great equaliser: they kill in the core radius and maim at the edge. Friendly fire is always on,
  and it is readable: grenade arcs and blast radii are shown.

### 3.2 Sight is the real weapon (jungle as mechanic)
Dense jungle is not decoration. It is the main tactical variable.
- **Foliage blocks line of sight** for both sides (vision ray tests against a foliage-density layer).
- **Firing reveals you.** A muzzle flash marks the shooter's position to everyone in hearing range for a few
  seconds. Suppressed or quiet approaches are possible, and noisy ones are punished.
- **Unseen enemies are not drawn.** You see what your soldiers see (soft fog-of-war on enemies, not on terrain).
- **Destruction changes sightlines.** Shooting up bushes, flattening huts and burning grass open firing lanes.
  The world you fight in is the world you shape.

### 3.3 Controls (default; to be playtested)
| Input | Action |
| --- | --- |
| LMB tap | Move selected fireteam there (path + formation) |
| LMB hold | Steer: the fireteam keeps heading for the cursor |
| RMB hold | Fire where the cursor points (selected team), also while moving |
| Shift+click / Shift+drag | Add a soldier's team / box-select teams |
| G / MMB | Grenade, with arc + radius preview while held, released to throw |
| R | Rocket (if carried) |
| 1 / 2 / TAB | Select fireteam A / fireteam B / everyone |
| Q / E | Rotate camera; F = interact (vehicles, hostages) |
| Wheel | Zoom; Space = recentre camera |

The team you control shoots **only when you fire** (playtest: automatic fire on it was confusing). The team you
aren't controlling **returns fire automatically**, so it isn't massacred while your attention is elsewhere.

### 3.4 Movement
- Navmesh pathfinding (`NavigationRegion3D` + `NavigationAgent3D`), re-baked locally when obstacles are destroyed.
- **Follow-the-leader:** the fireteam walks in a column behind its leader along the path and fans into a
  formation (oriented along the direction of travel) when it arrives or gets into contact.
- **"Hide behind that"** is one click: a move order placed right next to a wall, rock or sandbags (green ring) lines
  the squad up along that obstacle on the clicked side, hidden from the far side, instead of the wedge.
  In the open, wedge slots still snap to cover within a couple of metres.
- **Same side of the wall, always:** a soldier's final spot is rejected if a wall stands on the straight line
  between it and the point the player chose, or if reaching it means a long walk round an obstacle. He tucks in
  behind the point man instead. (Playtest: soldiers sent into a hut ended up outside its wall; one took "his" slot
  the long way round, alone, and died.)

### 3.5 Enemies
Small, readable behaviours, not a simulation:
- **States:** idle/patrol → suspicious (heard something, investigates) → combat → fleeing/regrouping.
- In combat they **use cover points**, **suppress** (pin a soldier, reducing his accuracy), and one per group tries to
  **flank**.
- New enemy types arrive gradually through the campaign: rifleman → machine-gun nest → grenadier → sniper in the
  canopy → dogs → armoured vehicles → helicopter.
- Telegraphing: a grenadier shouts and winds up; a sniper's laser glint sweeps before he fires.

### 3.6 Feedback (the "satisfying to shoot" list)
- Hit-confirm: a pixel-blood burst plus a short flinch on every hit; a heavier pop and a 40 ms hit-stop on kills.
- Tracers last long enough to read who is shooting whom; enemy tracers are a different colour.
- A directional damage indicator, and a flash on the soldier's HUD card when he is hit.
- Punchy weapon audio with a distant tail; ricochets and material-specific impacts.

---

## 4. Squad & soldier management

Light, but with consequences.

- **Roster:** up to 8 soldiers deploy per mission (exact cap TBD), split into **two fireteams**.
- **Names:** generated, renamable at any time. Names appear on the HUD, in radio chatter, debriefs, the memorial
  and the story.
- **Ranks from survival and kills:** Private → Corporal → Sergeant → Lieutenant. Each rank is a small, *noticeable*
  improvement (aim speed, steadiness under suppression, grenade range). Losing a sergeant hurts the odds.
- **Recruits:** after each mission, fresh recruits fill the gaps. They're green: slower aim, they panic under
  suppression. Veterans are precious.
- **Loadout:** pick each soldier's weapon from what the campaign has unlocked or captured (rifle, SMG, shotgun,
  LMG, marksman rifle). Grenades and rockets are a squad-wide supply that you find, not buy.
- **Scars:** soldiers who were badly wounded and survived get a visible scar/bandage variant. Cosmetic, but it tells
  their story.
- **The memorial:** every fallen soldier is recorded with name, rank, kills and the mission where he fell. Visible
  between missions and in the finale.
- **The bill:** each debrief includes HQ's itemised invoice for the operation ("1× soldier, Pvt. Kowalski:
  $340. Boots recovered: $12 credit."). It's pure satire with no economy behind it, and it gets darker as the
  campaign goes on.

No skill trees, no stats screens, no base building.

---

## 5. Story

### 5.1 Premise
The **Republic of Santa Calamidad**, a small tropical nation, has fallen to **General Vex**, who has kidnapped the
country's leading scientist, **Dr. Beaker**, and is building a superweapon codenamed **MONSOON**.

The government back home has a strict budget. The best units are busy, expensive or both. So
**Colonel Pennywise**, a man who measures victory in cost savings, sends the cheapest squad available.
Yours.

### 5.2 Cast
| Character | Role | Arc |
| --- | --- | --- |
| **The squad** | Player-named soldiers | The only ones who care about each other. |
| **Colonel Pennywise** | HQ, voice on the radio | Cheerful penny-pincher. As the dead pile up, his jokes get quieter. In Act 3 he finally has to choose between the budget and his soldiers. |
| **General Vex** | Villain | Theatrical, vain, eyepatch. Taunts the squad over captured radios and reacts to how you fight. |
| **Dr. Beaker** | Kidnapped scientist | Comic relief turned conscience. He knows what MONSOON really is. |

### 5.3 The twist (Act 3)
MONSOON was built from parts and funding that **Pennywise's own government sold to Vex**, back when Vex was a
"strategic partner". The squad was sent to clean up the evidence as cheaply as possible, and nobody at HQ expected
them to come home. The satire lands where the title points: everyone treats these soldiers as disposable except the
player.

### 5.4 Campaign: one continuous push
Each mission starts on the spot where the last one ended. Briefings reference what actually happened (who died,
what you destroyed, whether you rescued the hostages).

**Act 1 — Landfall (teaching the basics)**
1. **Beachhead on a Budget**: night landing from a leaking rubber boat; clear the beach bunkers. *(Movement, shooting, cover.)*
2. **Into the Green**: push inland through dense jungle to a radio relay. *(Sight and foliage, being spotted.)*
3. **The Ferryman's Village**: free a riverside village held by Vex's troops; secure the ferry. *(Destruction opens sightlines, civilians.)*
4. **River of No Reimbursements**: cross the river under fire; first machine-gun nests and grenadiers. *(Grenades, suppression.)*

**Act 2 — The Interior (escalation)**
5. **Paperwork in the Jungle**: raid a junta camp for intel on Dr. Beaker. *(Two fireteams, flanking.)*
6. **Convoy of Doom**: ambush a supply convoy on a jungle road. *(Vehicles, rockets, big explosions.)*
7. **The Prison Plantation**: rescue Beaker and other prisoners; escort them out. *(Escort, stealth option.)*
8. **Monsoon Season**: Beaker reveals what MONSOON is; fight back through a storm-soaked valley to the extraction, which never comes. *(Weather, abandonment.)*

**Act 3 — The Bill Comes Due**
9. **Off the Books**: HQ cancels the operation. The squad stays anyway and captures a jeep and a mortar. *(Captured weapons, vehicles.)*
10. **The Refinery**: destroy MONSOON's fuel supply. *(Big destruction set piece.)*
11. **Volcano Citadel**: assault Vex's fortress up the mountain. *(Everything combined.)*
12. **Final Invoice**: confront Vex, destroy MONSOON; Pennywise makes his choice. *(Boss, finale, memorial.)*

Story is delivered through short radio exchanges during play, 30–60 second in-engine cutscenes between missions,
and the debrief. No long text dumps. Mission titles keep the studio's tone.

### 5.5 Failure and continuity
- Losing a mission means a retry with the same pre-mission roster. The campaign never softlocks.
- If the whole roster is wiped, HQ "finds a few more in a filing cabinet": emergency recruits, and the story goes on.

---

## 6. Art direction: three deliberate layers

The chibi characters + realistic lighting contrast is the style, not a compromise. Each layer is deliberate:

1. **Realistic world.** Physically based materials, a real sun and sky, global illumination, volumetric fog and god rays
   through the canopy, wet surfaces after rain, convincing water.
2. **Miniature characters.** Chibis rendered like **painted tabletop figures standing in a real jungle**: subsurface
   skin, slightly satin paint finish, crisp contact shadows, strong rim light from the sun so they read against
   foliage. Faction colour is always readable (squad: olive + amber accents; junta: red/crimson details).
3. **Digital violence.** Blocky pixel cubes for blood, gibs, sparks and selected debris. It's the "videogame" layer, and the
   only place squares appear.

### 6.1 Rendering setup (Forward+)
- **GI:** SDFGI (dynamic, so it survives destruction). Fallback for lower settings: SSIL + ambient probes.
- **Post:** AgX tonemapping, SSAO, SSR on water and wet surfaces, TAA (or FSR 2 upscaling), mild bloom,
  subtle tilt-shift depth of field as an *option* (it strengthens the miniature look).
- **Atmosphere:** volumetric fog with height falloff; light shafts through the canopy; drifting ground mist in the
  morning missions.
- **Time of day and weather per mission** (night landing, humid noon, storm), so every mission looks distinct and the
  story's passage of time is visible.
- **Quality presets** (Low → Ultra) scale GI, shadows, foliage density, decal/gore budgets.

### 6.2 Dense jungle
- Layered vegetation: canopy trees, mid-level palms and ferns, ground cover and grass, all MultiMesh-instanced with a
  wind shader.
- **Interactive foliage:** plants bend around soldiers and get shredded by gunfire and blasts.
- **Canopy readability:** foliage between the camera and squad members dithers out, so the jungle can be dense
  without hiding the player's soldiers. Selected soldiers and visible enemies get a subtle silhouette outline when occluded.

---

## 7. Gore & aftermath

Brutal, stylised and persistent. Adjustable or disableable in settings.

- **Pixel blood:** every hit sprays cube particles (GPU particles with collision) that fly, bounce, and settle.
  Explosive deaths throw gibs: larger cubes plus detached limb pieces where the character rig supports it.
- **Painting the world:** where blood lands, it stays.
  - **Terrain:** a world-space *paint mask* texture sampled by the terrain shader. Blood, scorch and dirt are painted into
    it, so it has unlimited marks at a fixed cost and they follow the terrain perfectly.
  - **Walls, props, vehicles:** Godot `Decal` nodes with a budget and oldest-first recycling.
  - Blood soaks into the ground and darkens over time rather than vanishing.
- **Bodies stay** for the whole mission (budget-capped on low settings; oldest become settled static meshes).
- **Wounded soldiers** leave blood trails and show a bloodied material.

---

## 8. Explosions & destruction

### 8.1 Explosions
Layered, and each type has its own scale and character (grenade ≠ rocket ≠ fuel depot):
flash → dynamic light → fireball → shockwave (heat distortion ring) → rolling smoke → dust → pixel debris → lingering
smoke and embers → scorch painted into the ground. Low-end audio with distance delay for big blasts. Camera shake is
modest and adjustable.

### 8.2 Destruction
| Asset | Behaviour |
| --- | --- |
| Jungle foliage | Shredded by gunfire, flattened/burned by blasts; opens sightlines |
| Trees | Hit hard enough, they topple (physics), leaving a stump; the fallen trunk becomes new cover |
| Bamboo huts | Pre-fractured walls and roofs break apart and collapse |
| Sandbags, fences, crates | Burst into fragments; sandbags leak |
| Concrete bunkers | Damage stages: chipped → breached (holes you can shoot through) → collapsed |
| Vehicles | Damage stages → burning → explosion → persistent wreck (cover) |
| Fuel barrels | Chain reactions, burning ground |
| Terrain | Shape is permanent; it receives scorch, craters as decals/paint, blood |

Any destruction that changes walkable space triggers a local navmesh re-bake. Mission objectives can never become
unreachable.

---

## 9. Audio & music
- Weapon sounds that are punchy up close, with a distant tail, and material-specific bullet impacts.
- Jungle ambience that goes **quiet before an ambush** and swells back after a fight. It's a gameplay cue.
- Soldier barks keyed to names and situations ("Kowalski's down!", "Reloading!", "Grenade!").
- An original 80s action soundtrack: synths, gated drums, cheesy guitar. Music reacts to combat state (explore / contact / combat / aftermath).
- Pennywise and Vex as recurring radio voices.

---

## 10. Technical architecture

The remake is built as **scenes and data**, not one giant script. Guiding rule: studio motto #001.

```
Scenes/
  Game.tscn              — root: state machine (Menu, Briefing, Mission, Debrief, Barracks)
  Mission/Mission.tscn   — mission shell: camera, HUD, squad controller, rules
  Levels/*.tscn          — handcrafted levels (terrain, foliage, props, markers)
  Units/Soldier.tscn, Enemy*.tscn
  Props/*.tscn           — destructible props with authored damage stages
  UI/*.tscn              — HUD, pause, debrief, barracks, memorial
Scripts/
  Core/      — GameState (campaign + roster save), Settings, EventBus, Audio
  Units/     — Health, Weapon, Vision, Movement (Navigation), Squad/Fireteam, EnemyBrain
  Combat/    — damage pipeline (IDamageable), projectiles, explosions
  Fx/        — pooled effects: pixel particles, tracers, decals, paint mask
  Missions/  — objective components, triggers, wave spawners, story beats
  UI/
Data/
  Campaign/*.tres        — mission definitions, briefing lines, unlocks
  Weapons/*.tres, Enemies/*.tres
```

Principles:
- **Components over inheritance chains.** `Health`, `Weapon`, `Vision`, and so on are reused by soldiers, enemies and vehicles.
- **One damage pipeline:** everything hittable implements `IDamageable`. No `is X / is Y` chains.
- **Event bus** for cross-system notifications (unit died, objective done, explosion), so systems don't reference each other directly.
- **Pooling** for every short-lived effect. No per-particle `new StandardMaterial3D`; shared materials and GPU particles.
- **Missions are data + level scenes**, with objectives as components placed in the level. No mission logic in C# switch statements.
- **Save:** the campaign state + roster serialised to JSON in `user://`.

### 10.1 Reuse from the old project
- Character GLBs, faction JSONs (`Data/Factions`), UI art (Spark panels, icons), PBR terrain textures, cutscene cast.
- Sound bank where it holds up.
- **Code is rewritten**, consulting the old version for ideas (layered explosion recipe, blast falloff, roster records).

---

## 11. Deliberately cut or deferred
- Skirmish modes, hold-the-line and other side modes are deferred until the campaign is fun.
- Usable vehicles come back only in Act 3 (story-justified: captured jeep).
- Second campaign: no. One good campaign first.
- Mission editor, procedural missions, multiplayer: out of scope.

---

## 12. Vertical slice: Mission 1 + 2 at near-ship quality

Nothing else gets built until this feels right.

**Contents:** the night beach landing (M1) flowing into the first jungle push (M2), the barracks screen between them, one
debrief with the memorial and the bill.

**Acceptance criteria:**
- [ ] Squad moves on navmesh in a column and fans out in cover; never gets stuck on props.
- [ ] Jungle blocks sight both ways; firing reveals position; unseen enemies are hidden.
- [ ] Shooting feels punchy: hit-confirm, kill pop, readable tracers, impact sounds.
- [ ] Pixel blood bursts and paints terrain and walls; bodies persist.
- [ ] One grenade explosion and one bunker destruction at final quality.
- [ ] Lighting: night + dawn, volumetric fog, GI, miniature-looking chibis.
- [ ] Pennywise radio lines and one Vex taunt in mission; story continuity from M1 to M2.
- [ ] Stable 60 fps on Tom's machine at High during the biggest fight.
- [ ] Tom and Noor want to replay it.

---

## 13. Milestones
1. **Foundations:** project structure, camera, navmesh movement, fireteams, one weapon, one enemy (greybox).
2. **The 30-second loop:** sight system, enemy brain, lethality tuning, feedback pass. *Playtest gate.*
3. **Spectacle:** lighting setup, jungle foliage, pixel gore + paint mask, explosion, destruction.
4. **Vertical slice:** M1 + M2 content, story beats, barracks/debrief/memorial. *Playtest gate.*
5. **Act 1** complete → **Act 2** → **Act 3**, introducing one new enemy or mechanic per mission.
6. **Polish & release:** settings, performance budgets, audio pass, balancing.

---

## 14. Open questions
- Deployment cap: 6 or 8 soldiers? (Affects difficulty and HUD.)
- Fog of war on enemies: hard hide, or a "last known position" ghost?
- Tilt-shift on by default, or option only?
- Who writes the dialogue: Noor (draft) → Tom (approve)?
- Voice acting: none, synthesized, or text + grunts?
- Final names: Santa Calamidad, MONSOON, the mission titles. All placeholders until Tom approves.
