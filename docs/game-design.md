# Bagger: game design

A living document describing **where the game is heading**. It is the shared vision for the
maintainer and all coding agents.

> **This document is direction, not a requirement.** Only GitHub issues are requirements. Do not
> implement anything described here unless an issue asks for it. If an issue and this document
> disagree, the issue wins: point the difference out in the PR, and update this document if the
> maintainer confirms the change.

## 1. Vision

Bagger is an arcade excavator game set on **realistic construction sites**. Players take on real
earthmoving jobs: digging trenches and foundation pits, grading ground, loading trucks, clearing
sites. They finish each job quickly and precisely to earn stars.

The controls are arcade-accessible. The machines, sites, jobs and procedures are modelled on the
real world, so that players, and **especially kids, learn how real excavators and construction
sites work** while they play.

## 2. Design pillars

| Pillar | What it means for design decisions |
|---|---|
| **Satisfying earthmoving** | Digging, carrying and dumping must feel good: soil reacts visibly, the bucket fills, piles form and slump realistically. |
| **Real, not fantasy** | Real machine parts, real job types, real site procedures and safety rules, believable dimensions. No fantasy jobs or slapstick. Exaggerate only for playability (e.g. somewhat faster machines), never misrepresent. |
| **Learn by doing** | The game teaches real terms and practices in small, optional bites: a part name, a reason, a rule. It never shows a wall of text, and it gives no wrong facts. |
| **Easy to learn, rewarding to master** | Simple controls. Precision (exact depth, clean cycles, no hazard hits) earns the top rating. |
| **Short sessions** | One job takes about 3–10 minutes. |
| **Play anywhere** | Keyboard, gamepad and touch (phones and tablets) are first-class input methods. The game speaks the player's language and uses the units they know (metric or imperial). |

## 3. Learning content

### What players should learn

- **The machine:**
  - the names and purpose of the parts (undercarriage, slewing ring, house, counterweight, boom,
    stick, quick coupler, tools; see #3);
  - tracked vs. wheeled machines and when each fits;
  - which tool fits which job.
- **Operating:**
  - two joysticks control four movements, as in real cabs;
  - the dig cycle (cut → curl → lift → swing → dump → return);
  - why a smooth, combined motion is efficient.
- **Site procedures:**
  - survey stakes and marked target depths;
  - locating buried utilities before digging, and their paint markings;
  - placing the spoil pile away from the trench edge;
  - trench safety: deep trench walls must be sloped or shored;
  - loading trucks evenly.
- **Construction context:** why the work is done. Examples: a trench for a water pipe, a pit for a
  house foundation, grading so rainwater drains away.

### How it is presented

- **Job briefing:** one short "Why do builders do this?" text and one goal picture.
- **Machine guide:** a screen showing the excavator with labelled parts (reuses #3's component
  model).
- **Contextual tips:** short hints after mistakes, e.g. "Spoil too close to the edge: the trench
  wall could collapse." Shown at most once per job.
- **Results screen:** one "Did you know?" fact related to the job.
- **Glossary:** the terms the player has seen so far.

### Content rules

- **Facts must be correct.** Every real-world fact or rule shown to the player (dimensions, safety
  limits, colour codes, procedures) names its source in the issue or PR that adds it. Rules differ
  by country, so pick one consistent reference per topic and say which.
  - Example to verify before use: the German standard DIN 4124 limits unsupported vertical trench
    walls to 1.25 m depth.
- Language suitable for kids (short sentences, plain words, icons where possible), without being
  childish.
- Safety messages model good practice. The game never rewards unsafe behaviour.
- Quantities in content are stored in SI units and formatted when shown (section 7). Translated
  texts use placeholders (`{depth}`), never hard-coded numbers with units.

## 4. Game loop

### Seconds: the dig cycle

Position the bucket → cut into the soil → curl → lift → swing → dump → swing back. Fast, clean,
combined movements are the core skill. Every rule below exists to give this cycle a purpose.

### Minutes: the job loop

```
Job list ──► Briefing ──► Garage ──► Play ⇄ Pause ──► Results ──► Job list
            (goal, why,   (machine   (dig cycles,      (stars, time,
             par time)     setup)     markers, timer)   accuracy, tip)
```

### Progression (for now)

- **No career and no economy for now** (see Future ideas).
- Jobs are grouped into **chapters** (e.g. "Garden & house", "Roads & pipes", "Big sites"). The
  next job unlocks when the previous one is completed with at least ★.
- All machine configurations and tools are available in the garage, but some jobs restrict them
  (e.g. "wheeled machine only: this site is on a public road").
- **Best results per job** (stars, time, accuracy) are saved locally.

### Stars

| | Requirement |
|---|---|
| ★ | Job completed |
| ★★ | … within the par time |
| ★★★ | … within the par time, ≥ 90 % accuracy, no hazard hits or safety violations |

## 5. Jobs and modes

### Job types (realistic)

| Job | Goal | Teaches | Needs |
|---|---|---|---|
| **Trench** | Dig a marked trench to depth for a pipe | Target depth, spoil placement | #6 (#10 is the first job) |
| **Foundation pit** | Dig out a rectangle to a flat floor | Working to a level, benching | #6 |
| **Grading** | Shape the ground to a target slope | Drainage, slope | #6 |
| **Truck loading** | Fill arriving trucks evenly, without overloading | Cycle efficiency, load balance | AI truck (new) |
| **Site clearing** | Remove rocks and logs to marked drop zones | Grapple use | #8 |
| **Rock removal** | Break boulders, haul away the pieces | Breaker use | #9 |

### Hazards and rules (realistic)

- **Buried utilities:** pipes and cables marked with paint lines and stakes. Hitting one fails a
  ★★★ result and shows a tip. Use one real colour scheme consistently, with its source named.
- **Trench safety:** walls deeper than the reference limit must be sloped (benching); a vertical
  deep wall counts as a safety violation.
- **Spoil distance:** spoil dumped too close to the trench edge counts as a safety violation.
- **No-dig zones:** e.g. tree root zones and neighbouring property.
- **Fragile objects:** fences, site office, parked vehicles.

### Modes

- **Jobs:** the chapters above. This is the main mode.
- **Free play:** a sandbox site with every machine and tool, and no goals.
- **Operator challenges:** short skill tests inspired by real operator competitions ("excavator
  rodeos"), such as placing a ball in a barrel or stacking blocks, with local best times.

## 6. Input and platforms

Keyboard, **gamepads** and **touch** are supported. This affects the architecture early on:

- **A device-neutral action layer** (Core) with **analog axes in [−1, 1]** and buttons:
  - keyboard keys produce −1/0/+1, smoothed by the machine's ease-in;
  - gamepad sticks produce analog values with a dead zone;
  - touch joysticks produce analog values;
  - game code reads actions only, never devices.
- **Gamepad:** the browser Gamepad API with the `standard` mapping, which covers common USB and
  Bluetooth HID and XInput pads; WebHID is not needed.
  - The two sticks map naturally to the real **two-joystick operator layout** (e.g. the ISO
    pattern), which is itself learning content.
  - Driving (real machines use pedals or levers) goes on the triggers (analog) and the shoulder
    buttons turn; tool change, camera, garage and pause go on face and center buttons (#15).
  - Hot-plugging is supported: the game shows which input device is active.
- **Touch** (phones and tablets, landscape):
  - two on-screen joysticks (operator layout) plus buttons for driving and tool functions,
    multi-touch;
  - shown only when touch is the active input;
  - the canvas uses `touch-action: none`, so browser gestures don't interfere.
- **Every UI screen** works with mouse or touch, keyboard and gamepad (focus navigation). Touch
  targets are ≥ 44 CSS px; layouts are responsive down to phone size.
- **Mobile performance:**
  - target 60 fps on mid-range phones (30 fps minimum);
  - a cap on the drawing-buffer resolution (DPR), and triangle and draw-call budgets tracked via
    `EngineSnapshot`;
  - pause automatically when the page is hidden.

## 7. Languages and units

Players read the game in their own language and see measurements in the units they know.
Language and unit system are **separate settings**: an English speaker may want metric units, and a
German speaker abroad may want imperial units.

### Languages

- **English and German first**; more languages are added as data, without code changes.
- **All player-facing text comes from translation tables** addressed by keys: menus, HUD, briefings,
  tips, facts, glossary and key names. No text is hard-coded in game logic, HTML or JavaScript; JS
  only displays strings that Core has already translated.
- The default language comes from the browser (`navigator.languages`) and can be changed in a
  settings screen. The choice is saved locally.
- Missing translations fall back to English, but a unit test fails when a supported language lacks
  a key, so a PR cannot ship half-translated screens.
- **Real trade terms in each language**, because kids should learn the words used on real sites,
  e.g. German *Ausleger* (boom), *Stiel* (stick), *Löffel* (bucket), *Unterwagen* (undercarriage).
  These are examples; verify the terms against a source as for any fact.
- Layouts allow for longer text (German is often about 30 % longer than English): no fixed-width
  buttons that clip.
- Numbers follow the language's format, e.g. a decimal comma in German (`1,25 m`).

### Unit systems

| Quantity | Metric | Imperial (US customary) |
|---|---|---|
| Length, depth | m, cm | ft, in |
| Soil volume | m³ | yd³ (cubic yards, as used on US sites) |
| Speed | km/h | mph |
| Mass | t, kg | US tons, lb |
| Area | m² | ft², yd² |
| Angle | ° | ° |

- **The simulation always uses SI units** internally (1 unit = 1 m). Units are converted only when
  a value is formatted for display, so the unit choice never changes gameplay, scoring or replays.
- The default unit system comes from the browser locale (e.g. `en-US` → imperial, otherwise metric)
  and can be changed independently of the language.
- Jobs are defined in SI. Rounding rules per unit keep displayed values readable
  (e.g. 10 m → "32 ft 10 in").
- Optional learning aid: show the other system in small text where it helps, e.g. in the machine
  guide ("boom 5.2 m (17 ft)").
- **Rules and standards differ by country** (e.g. DIN in Germany, OSHA in the US). Each fact names
  its source and the country it applies to; variants per country can be added later.

### Technical notes

- Translation lookup and number/unit formatting live in Core, so they are unit-tested.
- .NET culture data (ICU) increases the WebAssembly download. #18 measured it (about 650 KB more
  with Brotli, +56 %) and chose a small formatter of its own: the app ships without ICU
  (`InvariantGlobalization`), and each translation table defines its number separators.

## 8. Game systems (technical foundation)

Systems the jobs above rely on, in rough order of need. All rules live in `Bagger.Core`
(host-independent, deterministic, unit-tested); `Bagger.Web` only connects them to the browser.

| # | System | Purpose |
|---|---|---|
| S1 | **Game states and pause** | A state machine: Boot → Main menu → Job list → Briefing → Garage → Playing ⇄ Paused → Results. Paused means no simulation ticks (determinism). Auto-pause on blur or page hidden. |
| S2 | **UI screens** | One pattern for every screen: an HTML overlay rendering a view model computed in Core, with a screen stack (e.g. pause over HUD). Mouse, touch, keyboard and gamepad navigation. Used by the garage (#3), HUD (#7), menus, briefing and results. |
| S3 | **Input devices** | A device-neutral action layer (analog axes and buttons) with keyboard, gamepad and touch sources (see section 6). Builds on #4's `KeyMap`. |
| S4 | **World and update order** | A `World` holding all entities (machine, objects, trucks, markers), updated by systems in a fixed order: input → machine → soil → objects → job rules → presentation. Lightweight; not a full ECS. |
| S5 | **Game events** | Typed events (`SoilRemoved`, `SoilDumped`, `ObjectPickedUp`, `HazardHit`, `SafetyViolation`, `JobCompleted`, …), so scoring, HUD, tips, tutorial and later sound stay decoupled. Also observable in tests. |
| S6 | **Jobs, goals and scoring** | Jobs as data: site, goals, rules, par time and learning content. They are built from reusable goal pieces (`ExcavateVolume`, `GradeToProfile`, `LoadTrucks`, `DeliverObjects`, `BreakBoulders`) and rule pieces (`TimeLimit`, `NoDigZone`, `BuriedUtility`, `TrenchSafety`, `SpoilDistance`). Each piece checks progress by querying the world (e.g. `ISoilVolume`). |
| S7 | **Saving** | Settings and per-job best results in `localStorage` through a small interop module, with a versioned schema. No backend and no online scores. The only place the game persists anything. |
| S8 | **Seeded sites** | Terrain shape, objects and buried utilities generated from a seed, so jobs are reproducible and best results comparable. |
| S9 | **Tutorial and learning content** | Guided first jobs built from the same goal pieces as jobs, plus the briefing texts, tips, machine guide and glossary from section 3. |
| S10 | **Replays** | Record the per-tick input actions; deterministic replay reproduces a session exactly. Used for regression tests ("golden replays"), bug reports and later "ghost" runs. |
| S11 | **Settings and developer tools** | Settings: input bindings, graphics quality (#66), volume (#42). Developer tools: debug overlay, wireframe, in debug builds only. |
| S12 | **Sound** | Procedurally generated sounds behind `IAudioDevice`, like rendering behind `IGraphicsDevice`: Core synthesizes short clips once (like the procedural meshes), decides what plays from the machine state and game events (S5), and sends one batch of voice parameters (gain, pitch) per frame; a thin Web Audio module plays them. Audio is output only and never affects the simulation. No sound files for now; a recording could later replace a single clip without changing the API. Music is planned but not drafted yet. |
| S13 | **Languages and units** | Translation tables with English fallback and a completeness test, language and unit-system settings, SI-to-display formatting (section 7). |

## 9. Roadmap

Filed issues, grouped by milestone. The *blocked by* links on GitHub are the source of truth for
ordering.

| Milestone | Issues |
|---|---|
| **Phase 1: Drivable excavator** (keyboard first) | #2 rendering (done), #14 game states, pause and UI screens (S1, S2), #18 languages and units (S13), #3 excavator model and garage, #4 keyboard controls (analog-ready actions) |
| **Phase 2: Digging** | #17 world, update order and game events (S4, S5), #5 soil terrain, #6 digging, #7 HUD and help, #53 digging contact (the bucket cannot pass through the soil), #54 digging feel (gradual cutting and graded resistance), then the digging model ([`digging.md`](digging.md)): #86 cut only while the cutting edge leads, #87 the swing meets the soil, #88 a full bucket spills, #89 the bucket pushes soil near the surface, #90 pour as soon as the mouth clears the soil |
| **Phase 2b: Gamepad & touch** (starts after Phase 2) | #15 gamepad (S3), #16 touch controls (S3), #58 full screen on phones and tablets held in landscape |
| **Phase 2c: Graphics polish** (starts after Phase 2b) | #23 smooth shading and hemispheric ambient light, #24 sun shadow map, #25 chamfered box and swept tube primitives, #26 hoses, chamfers and bolt heads |
| **Phase 2d: Sound** (after Phase 2c by order; #41–#44 can run in parallel, as they do not need Phase 2) | #41 audio foundation and menu sounds (S12), #42 volume settings (S11), #43 engine, hydraulics and travel sounds, #44 travel alarm and horn, #45 digging sounds |
| **Phase 3: Tools & objective** | #8 grapple, #9 breaker, #10 job framework with stars and results, first job: trench (S6) |
| **Phase 4: Advanced graphics** (after Phase 3; the foundations #65–#67 and the turning wheels #72 can start earlier) | #65 linear lighting, sRGB output and tone mapping, #66 graphics quality setting (S11), #67 instanced drawing, #68 materials (specular highlights and reflections), #69 sky, distance fog and ground to the horizon, #70 see-through cab glass, #71 cab interior, #72 wheels turn and front wheels steer, #73 moving crawler tracks, #74 cab controls follow the input, #75 generated textures and soil surface detail, #76 surface detail on the excavator, #77 exhaust smoke and digging dust, #78 ruts from tracks and tyres, #79 soil shadows |
| *No milestone* (started by number, independent of the phases) | #30 automated releases with versions, #31 project website on GitHub Pages |

Not filed yet, roughly in this order: saving (S7), machine guide and tutorial (S9), hazards and
safety rules, seeded sites (S8), replays (S10), truck loading, operator challenges.

## 10. Future ideas (parked)

- **Career mode:** an earthmoving company with money, machine purchases and upgrades (hydraulic
  speed, bigger buckets, engine), reputation unlocking new sites. The chapter/star structure above
  is designed so a career can be added on top later.
- **Music** (S12): background music for menus and jobs, with its own
  volume setting. Planned; to be drafted later.
- **More sounds:** grapple and breaker sounds come with #8 and #9; spatial (3D-positioned) sound
  and different soil types are not planned yet.
- **More machines:** mini excavator, long-reach excavator, wheel loader, dump truck driving.
- **Operator figure:** a seated operator in the cab, which also shows players the machine's size.
- **Day and night cycle:** the sun's direction and color change over a job (lighting is already a plain
  input, see #24).
- **Voxel soil** behind `ISoilVolume` (overhangs, tunnels).
- **Physics:** stability and tipping (load charts are real learning content).
- **More languages** beyond English and German.
- **Online leaderboards:** would need a backend; out of scope for now.

## 11. Decision log

| Date | Decision |
|---|---|
| 2026-12-06 | Standalone .NET 11 WebAssembly, no Blazor; WebGL2 rendering. |
| 2026-12-06 | Procedural low-poly 3D models generated in C#; no imported model files for now. |
| 2026-12-06 | Soil as a heightfield behind a representation-neutral API, so it can move to voxels later. |
| 2026-12-06 | Arcade kinematic machine physics (no mass, tipping or collisions) for the first iterations. |
| 2026-12-06 | Machine configuration through an in-game garage menu, not URL parameters (#3). |
| 2026-12-06 | Extra tools as separate issues: grapple (#8), breaker (#9). |
| 2026-12-07 | **No career/economy for now**; jobs in chapters with stars. Career kept as a future idea. |
| 2026-12-07 | **Realistic construction sites**; the game should teach real machines and site practice, especially to kids. Facts must be sourced. |
| 2026-12-07 | **Sound deferred**; approach to be decided later. |
| 2026-12-07 | **Gamepad (HID via Gamepad API) and touch (mobile)** are first-class input methods. |
| 2026-12-07 | **Local saving only** (`localStorage`), no backend. |
| 2026-12-07 | **Keyboard first:** gamepad (#15) and touch (#16) go into a separate milestone, *Phase 2b*, which starts after Phase 2 (Digging). Input actions are analog-ready from #4 on. |
| 2026-12-07 | Game states and UI screens (#14) come before the garage (#3); world and events (#17) before the soil terrain (#5). #10 became the job framework. |
| 2026-12-07 | **Conventional Commits** for commit messages and PR titles. |
| 2026-12-07 | **Multiple languages** (English and German first) and **metric and imperial units** as separate player settings; the simulation stays SI internally. The unit option is labelled **"Imperial"** in the game (the units are the US customary ones). Filed as #18, before #3. |
| 2026-12-07 | **Graphics polish** (*Phase 2c*, #23–#26): the procedural low-poly decision stays, but round parts get smooth shading, the scene gets hemispheric ambient light and a sun shadow map (with self-shadowing), and components gain chamfers, hydraulic hoses and bolt heads. No textures or imported models. |
| 2026-12-07 | **Releases and website:** every merged change to the game that passes CI becomes a release automatically (#30). The SemVer version is calculated from the Conventional Commit types of all non-merge commits, and the release gets a tag, notes and a zip. The public website (#31) is built with **Astro** and hosted on **GitHub Pages** (`rgueldenpfennig.github.io/bagger/`), in English and German, and always serves the latest release at `/play/`. No cookies, analytics or third-party requests. npm is allowed only for the site (`site/`). |
| 2026-12-07 | **Full commit history is kept:** PRs may be merged with merge commits (or rebased); squash merging is not required. Every commit follows Conventional Commits, because every commit's type counts for the version. |
| 2026-12-07 | **No legal pages (imprint, privacy statement) for now**, and no milestone for #30/#31. Constraint noted: GitHub Pages cannot set custom headers (COOP/COEP), so multi-threaded WebAssembly is not available while the game is hosted there. |
| 2026-12-08 | **Sound** (*Phase 2d*, #41–#45): sounds are **generated procedurally** in C# (no sound files), behind `IAudioDevice`, and never affect the simulation. The milestone comes after Phase 2c by order, but its issues that do not need Phase 2 may be worked on in parallel. The travel alarm and horn follow real site practice ([ISO 9533:2010](https://www.iso.org/standard/42250.html)). **Music** is planned and will be drafted later. |
| 2026-12-10 | **Advanced graphics** (*Phase 4*, #65–#79), after Phase 3 by order; the foundations and the turning wheels may start earlier. The game stays arcade, but looks more realistic: correct color and light, materials, a sky, a see-through cab with an interior, moving wheels and tracks, particles, ruts and soil shadows. **Textures are allowed, but only generated in C#** (like the sounds), so there are still no texture, sound or model files. This replaces "No textures" from 2026-12-07. Only WebGL2 core features (no float render targets or compressed texture formats), with a quality setting for phones. |
| 2026-12-12 | **Digging model** in [`digging.md`](digging.md): nothing passes through soil without a consequence; every motion of the bucket cuts, pushes or is blocked, the swing included. Soil enters only while the cutting edge leads (at most 20° toward the floor). A full bucket spills what it sweeps; near the surface the bucket pushes soil; the swing meets the soil with a graded side resistance. |
