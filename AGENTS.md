# AGENTS.md

Instructions for AI coding agents (Claude Code, GitHub Copilot, Codex, Cursor, …) and humans working
on this repository. This file is the single source of truth; `CLAUDE.md` only imports it.

## Project

**Bagger** is an arcade 3D excavator ("Bagger") simulation game that runs in any modern browser.
It is written in C# and compiled to **WebAssembly** with the .NET 11 SDK. **No Blazor.** The page is
plain HTML + a few small ES modules that boot the .NET runtime and call into C# via
`[JSImport]`/`[JSExport]`. Rendering uses **WebGL2**.

The game is built iteratively. Requirements live in **GitHub issues**; each issue is implemented on
its own branch and delivered as a pull request that the maintainer reviews and merges. Do not invent
gameplay that no issue asks for.

The game's direction (vision, gameplay loop, learning goals, input platforms, planned systems,
decision log) is described in [`docs/game-design.md`](docs/game-design.md). Read the sections
relevant to your issue for context. It is **direction, not requirements**: issues win when they
differ, and nothing from it is built without an issue.

Planning metadata on GitHub:
- **Dependencies** use GitHub's native *blocked by* relationship between issues (shown in the issue
  sidebar). They are the source of truth for ordering; issue bodies may mention them in prose too.
- **Milestones** group issues into phases (`Phase 1: Drivable excavator`, `Phase 2: Digging`, …).
- The maintainer's GitHub Project board tracks status. Agents cannot edit it; it follows the PRs:
  an issue moves to **In progress** as soon as a PR with `Closes #<N>` exists (the project workflow
  *Pull request linked to issue*), which is why agents open a draft PR right after their first commit,
  and to **Done** when that PR is merged.

## Tech stack

| Concern            | Choice                                                                    |
|--------------------|---------------------------------------------------------------------------|
| Language / runtime | C# (latest), .NET 11 (`global.json` pins SDK 11.0.100, `latestFeature`)   |
| Browser host       | `Microsoft.NET.Sdk.WebAssembly` (standalone WASM app, `wasm-tools` workload) |
| Rendering          | WebGL2 via thin JS module (`wwwroot/webgl.js`) behind `IGraphicsDevice`   |
| Sound              | Web Audio via thin JS module (`wwwroot/audio.js`) behind `IAudioDevice`; clips synthesized in Core |
| Unit tests         | MSTest (`MSTest.Sdk`, Microsoft.Testing.Platform)                         |
| Browser tests      | Microsoft.Playwright (.NET) + MSTest, headless Chromium                   |
| Coverage           | Microsoft.Testing.Extensions.CodeCoverage + `eng/check-coverage.cs` gate  |
| CI and releases    | GitHub Actions (`.github/workflows/ci.yml`), `eng/next-version.cs`        |
| Test report        | `dorny/test-reporter` (TRX → passed/failed/skipped in the CI run summary) |
| Website            | Astro (static, `site/`) on GitHub Pages (`.github/workflows/pages.yml`)   |
| Packages           | Central package management (`Directory.Packages.props`); npm only in `site/` |

## Repository layout

```
src/Bagger.Core/         Pure C# game/engine logic. NO browser, JS-interop or Web APIs.
  Timing/                FixedTimestep, GameTime
  Input/                 (overview in Input/README.md) Device-neutral action layer: ActionFrame (per-step analog axes in [−1, 1] plus held/pressed
                         actions; sources merged, the larger absolute value wins) and ControlInput (the machine's axes);
                         game code reads actions only. Keyboard: InputBuffer, InputState (keys = KeyboardEvent.code
                         strings), KeyMap (actions → keys, plain data). Gamepad (standard mapping): GamepadState,
                         GamepadMap (actions → inputs, plain data, ISO layout), GamepadResponse (radial dead zone,
                         triggers), GamepadStyle (Xbox or PlayStation button names, from Gamepad.id). Touch:
                         PointerInput (pointer events as the host batches them), TouchLayout (on-screen controls
                         in CSS px for a viewport), TouchControls (pointer capture, TouchJoystick math, Drive/Work
                         mapping) + TouchView/TouchJson (what touch.js draws). IInputBindings (the active device's bindings as players see them;
                         KeyboardBindings + KeyLabels, GamepadBindings + GamepadLabels)
  Graphics/              (overview in Graphics/README.md) IGraphicsDevice (rendering abstraction), MeshBuilder/Mesh
                         (flat or smooth side walls, chamfered boxes, swept tubes), Camera, GlProjection,
                         SceneLighting (sun + hemispheric ambient), ColorSpace + SrgbColor (palettes in sRGB,
                         meshes linear) + ColorPipeline (tone map and sRGB encoding, mirrors the shader's output),
                         ShadowSettings + ShadowProjection + ShadowPass (sun shadow map fitted around the excavator),
                         InstanceBatch (per-frame draw list), MeshRegistry, RenderStats, Viewport (window size,
                         devicePixelRatio, touch screen, full screen) + PixelRatio (the cap at 2), IDisplay
                         (enter/leave full screen; FixedDisplay does nothing)
  Audio/                 IAudioDevice (sound abstraction; states Locked/Running/Suspended/Unavailable), SoundSynth
                         (deterministic clips from oscillators, noise and an envelope), SoundClip, AudioBatch
                         (per-frame voices plus master and effects gain), SoundPlayer (drops sounds unless running,
                         one submit per frame), AudioVolume (master/effects in 10 % steps, mute; gain = square of
                         the slider), MenuSounds (a click when an item is confirmed or a volume changes; focus
                         moves and Back are silent), MachineSounds (looped engine, hydraulics, relief, track and
                         tyre clips, tool clunk), MachineAudio (engine load stepped per tick, voices per frame
                         interpolated with the loop's alpha; idles quietly while paused, silent in the main menu).
                         AudioBatch carries one-shots and loops; a loop plays only while every frame lists it
  Diagnostics/           EngineSnapshot (+ JSON; with camera, shadow map, display and the audio voices) exposed to browser tests; FrameRateCounter (F3 readout);
                         BuildVersion (the version players see)
  Localization/          Translations (embedded tables Translations/<lang>.json) + TextKeys, NumberFormatter,
                         UnitFormatter (SI → metric/imperial), UnitConversion, LocaleDefaults, Localizer
  Settings/              PlayerSettings (language, unit system, volume), SettingsStore (JSON via IKeyValueStore;
                         fields added later are optional and load with their defaults)
  States/                GameStateMachine (Boot → MainMenu → Playing ⇄ Paused) with observable transitions
  Simulation/            World (entities with stable ids, systems run in SystemPhase order), IGameSystem,
                         GameEvents (typed struct events, delivered at the end of the tick) and the first events
  Soil/                  ISoilVolume (representation-neutral soil: surface/solid/raycast queries, VolumeInside
                         and Remove with IToolShape (OrientedBox, Capsule), Deposit, Settle(budget) to the angle of repose,
                         TotalVolume, dirty chunks); HeightfieldSoil
                         (the only class that knows it is a grid), ISoilMesher + HeightfieldMesher (smooth
                         normals, SoilColors by depth), SoilRenderer (re-meshes at most N dirty chunks per frame),
                         TestTerrains (the levels flat, test-slope, test-pit; chosen in the pause screen's level menu)
  Hud/                   Non-modal HUD and key help panel (next to the screens, like the F3 readout): HudModel
                         (formatted values, compared to push only changes), HudPresenter (throttles gauges), KeyHelp
                         (help table generated from IInputBindings), HudTexts + HudJson (labels and table for hud.js)
  Ui/                    Screen system: ScreenStack, Screen + items (button, option group, slider, text, note),
                         NavigationCommand, ScreenFeedback (what a key, click or hover did), ScreenKeyMap,
                         GamepadNavigation (D-pad/stick with repeat delay, A, B), ScreenViewModel (+ ScreenJson),
                         UiPresenter (change detection)
  Excavators/            (overview of digging and soil contact in Excavators/README.md) Modular excavator: components as data (records with mount points and joints),
                         ExcavatorDefinition (validated assembly), BuiltInParts, PartsCatalog,
                         SoundTuning (EngineSound, HydraulicsSound, TravelSound: how a component sounds),
                         ExcavatorKinematics (forward kinematics), Excavator (pose, joints, motion, tool change,
                         digging), ToolLoad (a tool's soil: cut, hold, dump; rules in DigTuning; tools give their
                         cutting shape and outline as ToolDigging), ToolContact (the tool's depth in the soil; a
                         step that does not cut stops at DigTuning.MaxPushDepth, see Excavator.Update),
                         Motion (arcade kinematic drive and joint model; tuning lives in the components),
                         PlayArea (keeps the undercarriage on the soil), VehicleGrounding (height, pitch and
                         roll from the soil under the footprint), ExcavatorCamera (chase and cab views),
                         ExcavatorMeshes + ExcavatorRenderer (procedural meshes, built once per device; the soil
                         in the bucket scales with its fill), HoseRouting (hydraulic hoses: waypoints per frame from
                         pins and ports, drawn as straight pieces stretched along their axis)
  GameShell.cs           Owns loop, game state, settings and screens; routes input (keyboard, gamepad,
                         touch); defines main menu, pause, settings, level, garage and rotate-hint screens
  GameLoop.cs, IGame.cs  Host-independent loop driving an IGame (simulates only while Playing)
  GameScene.cs           Current IGame: a World with the excavator entity, the soil and cameras;
                         respawns it from a catalog selection and cycles its tools
  GameSceneSystems.cs    The scene's world systems: player input, machine, digging and soil settling, camera,
                         machine audio
src/Bagger.Web/          WASM host: GameHost ([JSExport]), Interop/ ([JSImport]), wwwroot/ (HTML/JS/CSS;
                         ui.js is the generic screen renderer (mouse hover focuses items) and the corner garage
                         button, hud.js shows the HUD and key help, storage.js wraps localStorage, audio.js plays
                         clips with Web Audio, gamepad.js polls navigator.getGamepads() once per frame,
                         touch.js batches the canvas's pointer events per frame and draws the touch controls,
                         display.js enters and leaves full screen and reports whether the page is in it)
tests/Bagger.Core.Tests/ Unit tests for Bagger.Core (fast, no browser)
tests/Bagger.E2E/        Headless-browser tests; building it publishes Bagger.Web into bin/.../app/
eng/                     Build/CI helper scripts (C# file-based apps: `dotnet run eng/<file>.cs`): coverage
                         gate (check-coverage.cs), release version and notes (next-version.cs)
docs/game-design.md      Game vision, gameplay loop and planned systems (direction, not requirements)
site/                    The website (Astro, English and German) with the latest release at /play/ (see "Website")
tools/sound-lab/         Dev tool: tune SynthParameters by ear in the browser, copy the C# back (see its README);
                         SoundLabTests (E2E) keep its JS port and values identical to SoundSynth and the C# sounds
.claude/skills/          Project-specific agent skills (see "Skills" below)
```

## Architecture rules

1. **Bagger.Core stays host-independent.** Everything that can be unit-tested lives here. It must
   not reference `System.Runtime.InteropServices.JavaScript`, browser APIs or Web SDKs.
2. **Bagger.Web stays thin.** It only translates between the browser and Core (`GameHost`,
   `Interop/*`). JS modules in `wwwroot/` are low-level primitives; no game logic in JavaScript.
3. **Deterministic simulation.** `IGame.Update` runs at a fixed 60 Hz step via `FixedTimestep`.
   No wall-clock time, `DateTime.Now`, or unseeded randomness inside the simulation; pass seeds in.
   Rendering may interpolate with `alpha`.
4. **Rendering goes through `IGraphicsDevice`.** Extend the interface (and its WebGL2 implementation
   and the unit-test fake) instead of calling JS from game code. **Sound goes through `IAudioDevice`**
   the same way (Web Audio implementation, unit-test fake): Core synthesizes the clips (`SoundSynth`)
   and decides what plays; audio is output only and never feeds back into the simulation. Tune new
   sounds in `tools/sound-lab` and list them in its `sounds.js`; a change to `SoundSynth` is ported to
   its `synth.js` (`SoundLabTests` fails until both agree).
5. **Interop is a hot path.** Minimize JS↔.NET calls per frame; batch data (spans/arrays) rather than
   calling once per object. See the `wasm-interop` skill.
6. **Trimming-safe code.** The app is published trimmed. Avoid reflection-based serialization; use
   System.Text.Json source generation (see `EngineSnapshotJson`).
7. **Menus are screens.** Every menu, overlay or dialog is a `Screen` on the `ScreenStack` in Core,
   navigated with device-neutral `NavigationCommand`s and drawn by the generic `wwwroot/ui.js`. A new
   screen needs only Core code (no new JS, no new interop); give its items stable ids, which become
   `data-testid="screen-<id>"` / `"item-<screen>-<item>"`.
8. **Test hook.** `window.bagger.getState()` returns `EngineSnapshot` as JSON. Extend the snapshot
   when new state must be observable from browser tests; keep it read-only.
9. **Text and units are localized; the simulation stays SI.** Every player-facing text goes through a
   translation key (`TextKeys` + one entry in **every** `Localization/Translations/<lang>.json`, which
   a unit test enforces) and is looked up in Core; no text is hard-coded in C#, HTML or JS (only the
   page title and `Loading…`, shown before .NET runs). Texts with values use placeholders
   (`"Dig to {depth}"`). Quantities are stored and simulated in SI units (m, m³, m/s, kg, rad) and
   shown only through `UnitFormatter`, never formatted by hand. The app ships without ICU culture
   data (`InvariantGlobalization`), so never format numbers with `CultureInfo`; use `NumberFormatter`.
10. **The world updates in one fixed order.** Simulation code is an `IGameSystem` of the scene's `World`,
    which runs once per tick by `SystemPhase`: **input → machine → soil → objects → rules →
    presentation** (systems of one phase run in the order they were added). Systems do not call each
    other: they share the world's entities (stable `EntityId`s, iterated in id order) and talk through
    game events. Events are `readonly record struct`s implementing `IGameEvent`, published into
    `World.Events` and delivered to subscribers in publish order at the end of the tick; events
    published while delivering wait for the next tick, and events raised between ticks (menus) are
    delivered at the end of the next tick, or of the frame while the simulation is stopped. Publishing
    must not allocate. The last 32 delivered events appear in `EngineSnapshot.RecentEvents`.

11. **Gameplay code talks to soil only through `ISoilVolume`.** Queries and edits are in world space
    (meters) with world-space tool shapes; grid indices, height arrays and chunk sizes stay inside
    `HeightfieldSoil` and its mesher, so the soil can later be backed by voxels. Simulate in SI units:
    volumes in m³. Moving soil conserves it: what a tool removes it holds, what it dumps it deposits, and
    settling (`Settle`, a fixed budget per tick) only moves soil, so soil + tool volume stays constant.

## Commands

Run from the repository root. One-time setup: install the .NET 11 SDK, then
`dotnet workload install wasm-tools`.

```bash
dotnet build                                   # builds everything, publishes the app for E2E
dotnet test                                    # all tests (unit + browser)
dotnet test --project tests/Bagger.Core.Tests  # unit tests only (fast)
dotnet test --project tests/Bagger.E2E         # browser tests only
dotnet run --project src/Bagger.Web            # play locally at http://localhost:5080
dotnet format --verify-no-changes              # style check (CI-equivalent formatting)
dotnet run eng/next-version.cs                 # the version main would be released as now
dotnet run eng/next-version.cs -- --self-test  # check the version calculation (CI runs it)
```

Coverage (the same gate CI enforces: ≥95 % line, ≥90 % branch on Bagger.Core):

```bash
dotnet test --project tests/Bagger.Core.Tests --coverage --coverage-output-format cobertura \
  --coverage-output coverage.cobertura.xml --coverage-settings "$PWD/codecoverage.settings.xml" \
  --results-directory "$PWD/TestResults/unit"
dotnet run eng/check-coverage.cs -- TestResults/unit/coverage.cobertura.xml
```

Website (from `site/`; Node LTS as pinned in `site/.nvmrc`):

```bash
npm ci           # install the exact locked dependencies
npm run dev      # dev server at http://localhost:4321/bagger/ (fetches the game once if missing)
npm run build    # fetch the latest release into public/play/, then build the static site into dist/
npm run check    # astro check: types and templates (CI runs it)
```

Browser tests need Chromium: `pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install --with-deps chromium`
(`--with-deps` needs apt; on other Linux distributions leave it out, see README "Browser tests").
Where Playwright's download is blocked but a Chromium exists (e.g. Claude Code cloud containers),
set `BAGGER_E2E_CHROMIUM_PATH` (cloud: `/opt/pw-browsers/chromium`).

## Definition of done (every change)

- [ ] Implements the linked issue's acceptance criteria — nothing more, nothing less.
- [ ] **All new/changed code is covered by automated tests.**
  - Logic in Bagger.Core → unit tests (MSTest). Keep the coverage gate green.
  - Anything visible or interactive in the browser (interop, rendering, input, UI) → at least one
    E2E test in `tests/Bagger.E2E` that drives the real app in headless Chromium.
- [ ] `dotnet build` has zero warnings (warnings are errors) and `dotnet test` passes.
- [ ] `dotnet format --verify-no-changes` passes.
- [ ] Docs updated when behavior, commands or architecture change (this file, README, skills).
- [ ] PR (opened as a draft at the start, see Workflow) has the template filled in, `Closes #<issue>`,
  and is marked ready for review.

## Coding conventions

- Follow `.editorconfig`. File-scoped namespaces, `_camelCase` private fields, nullable enabled.
- Public APIs get XML doc comments (`///`). Comments explain *why*, not *what*.
- Prefer small immutable types (`record`, `readonly record struct`) and pure functions in Core.
- Use `System.Numerics` (`Vector3`, `Matrix4x4`, `Quaternion`) for math. Coordinate system:
  right-handed, Y-up, 1 unit = 1 meter (see the `webgl-rendering` skill).
- Tests: `Method_Scenario_Expectation` names, Arrange/Act/Assert, one behavior per test, no sleeps in
  E2E tests (poll state with `WaitForStateAsync`).
- JavaScript: ES modules, no frameworks, no bundler, no npm dependencies unless an issue asks (the sound
  lab uses classic scripts, because browsers refuse module imports on `file://` pages). npm is
  allowed **only** in `site/` (the website, #31); the game itself never depends on npm.
- New NuGet packages: add the version to `Directory.Packages.props`; justify the dependency in the PR.

## Workflow (issue → branch → PR)

1. Read the issue completely, including comments. Ask in the issue/PR if requirements are unclear
   instead of guessing.
2. **Check dependencies** before writing code:
   `gh api repos/{owner}/{repo}/issues/<N>/dependencies/blocked_by --jq '.[] | "#\(.number) \(.state) \(.title)"'`.
   If any blocker is still `open`, stop and tell the user which issues block it; start only if they
   explicitly say to go ahead anyway (then build on the blocker's branch or PR, and say so in the PR).
3. Work on a dedicated branch per issue: `issue-<number>-<short-slug>` (if the environment assigns a
   branch name, e.g. `claude/...`, use that one).
4. Commit in small, logical steps using **Conventional Commits**
   (https://www.conventionalcommits.org):
   `<type>(<optional scope>): <imperative summary>`, subject ≤ 72 chars, no trailing period.
   - Types: `feat`, `fix`, `test`, `docs`, `refactor`, `perf`, `build`, `ci`, `chore`, `style`.
   - Scopes (optional): `core`, `web`, `render`, `input`, `soil`, `e2e`, `eng`, `agents`.
   - Breaking changes: `!` after the type/scope and a `BREAKING CHANGE:` footer.
   - Body explains *why*; footer references the issue (`Refs #12`).
   - Example: `feat(render): add instanced mesh batch (#2)`.

   PR titles follow the same Conventional Commits format, e.g. `feat(input): add gamepad support (#15)`.
   PRs are merged with **rebase and merge** (merge commits would work too), so every commit lands on
   `main` and **every commit's type counts for the release version** (see Releases), not only the PR
   title. Choose each type honestly: a `feat` commit makes the next release a minor one.
5. **Open a draft PR right after the first commit**: push the branch and open a draft PR to `main`
   whose title follows the rules above and whose body contains `Closes #<N>`. This moves the issue to
   *In progress* on the project board and shows the work early. Keep pushing to it.
6. Run the full Definition of Done locally, fill in `.github/pull_request_template.md` in the PR body
   and mark the PR **ready for review**. The maintainer reviews only PRs that are ready; never merge
   yourself. Address review comments with new commits (no force-push after review starts).

## Releases

Releases are automatic; agents never tag or release by hand. PRs are merged with **rebase and
merge**, so `main` has no merge commits and every commit of a PR reaches it.

- **When:** CI on a push to `main` (or a manual *Run workflow* on `main`) releases when the push has
  commits since the last `v*` tag and game files changed since that tag: `src/**`, `global.json`,
  `Directory.Build.props`, `Directory.Packages.props`. Changes only to tests, docs, `site/`, `.claude/`
  or `.github/` do not release; they ride along in the next release. A manual run always releases
  (if there are new commits).
- **Version (SemVer):** `eng/next-version.cs` reads the subjects (and `BREAKING CHANGE:` footers) of all
  **non-merge** commits since the last `v*` tag. The largest bump wins: `feat` → minor; `fix`, `perf`,
  any other type and non-conventional subjects → patch; breaking (`type!:` or the footer) → minor while
  `0.x`, major from `1.0`. The first release is `v0.1.0`.
- **Same build:** the version is calculated before the build and passed as `-p:Version=…`; the SDK
  appends `+<commit>` to `InformationalVersion`. The release asset `bagger-web-vX.Y.Z.zip` is the
  published `wwwroot` the E2E tests ran against, without the `.br`/`.gz` copies.
- **Not a release:** PR, dev and local builds carry `<next>-dev` (`Directory.Build.props` defaults to
  `0.0.0-dev`), shown in the game as e.g. `0.3.0-dev+abc1234` (`BuildVersion.ToDisplay`). The main
  menu shows "Version {version}"; `EngineSnapshot.Version` holds the same text.
- **Notes:** commit subjects since the previous tag, grouped into *Features* (`feat`), *Fixes* (`fix`,
  `perf`) and a collapsed *Other changes* (everything else). Each entry links the PR that merged the
  commit into `main`, which the release asks the **GitHub API** for (`commits/{sha}/pulls`, passed to
  `eng/next-version.cs` as a `--pull-requests` map file; the job has `pull-requests: read`), or else
  the `Merge pull request #N` commit that brought it in. A subject's trailing `(#N)` is shown as the
  **issue**: e.g. `add game state machine (#19, issue #14)`. A failed lookup only leaves that entry
  without its PR link and warns in the log and the run summary; it never stops a release.
- **Serialized:** runs on `main` share a concurrency group without cancel-in-progress, so two quick
  merges give two consecutive versions. (GitHub keeps only the newest *pending* run per group; with three
  merges in quick succession the middle run is skipped and its commits go into the third release.)
- **Permissions:** only the `release` job has `contents: write`; the build job reads contents and
  pull requests.
- **Dry run:** *Run workflow* with `dry-run` on any branch builds and tests with the release version
  and uploads the `release` artifact (zip + notes, also shown in the run summary) without tagging.

## Website

The public website is the Astro project in `site/`, deployed to GitHub Pages at
https://rgueldenpfennig.github.io/bagger/ (English) and `/bagger/de/` (German). It shows what the game
is, a screenshot, the current version with its release date and notes, how to play and what players
need, and links **Play now** to `/bagger/play/`.

- **The game is never rebuilt for the site.** `npm run build` runs `site/scripts/fetch-game.mjs`, which
  downloads the latest GitHub Release asset `bagger-web-vX.Y.Z.zip`, unpacks it unmodified into
  `site/public/play/` and writes `site/src/data/release.json` (version, date, notes URL). Both are
  generated and ignored by Git.
- **Only Astro core**, plus `@astrojs/check` and `typescript` for `astro check`; no UI framework or
  integration without a reason in the PR. All texts live in `site/src/i18n/ui.ts`, in both languages
  (a missing German text fails `astro check`).
- **Privacy:** no cookies, analytics or third-party requests (fonts, CDNs, embeds). Everything is
  self-hosted; a browser test proves that every request stays on the same origin.
- **Shared origin and storage:** all of the account's `github.io` project sites share the origin
  `https://rgueldenpfennig.github.io`, and with it `localStorage`. Every key the game stores must keep
  the `bagger.` prefix (today `bagger.settings`), so it cannot collide with another project site.
- **Pages limits:** no custom headers (so no COOP/COEP and no multi-threaded WebAssembly) and no
  precompressed `.br`/`.gz` files (the release zip leaves them out; Pages compresses on the fly).
- **Deployment** (`.github/workflows/pages.yml`, concurrency group `pages`, never cancelled): after
  every release (called by `ci.yml`), on pushes to `main` that change `site/**`, and by hand. After
  deploying, a smoke check requires `/bagger/` and `/bagger/play/` to answer 200 and the home page to
  show the released version; the run summary reports the game's transfer size on Pages. One-time
  setup (done): Settings → Pages → Source: **GitHub Actions**.
- **CI on every run** installs, checks and builds the site, and the browser tests in
  `tests/Bagger.E2E` (`Website*Tests`) serve it at `/bagger/` with the current game build at
  `/bagger/play/`. Locally they are skipped (inconclusive) until the site is built; with `CI=true` a
  missing site fails them. `BAGGER_E2E_SITE_PATH` points them at another build.

## Skills

Agent skills (agentskills.io format) used in this repo:

- **Project skills** in `.claude/skills/`:
  `issue-to-pr`, `write-issue`, `wasm-interop`, `webgl-rendering`, `e2e-browser-tests`.
- **Official .NET skills** from [dotnet/skills](https://github.com/dotnet/skills), enabled for Claude
  Code via `.claude/settings.json` (plugins `dotnet`, `dotnet-test`, `dotnet11`). Other agents can
  install the same plugins from that marketplace.
