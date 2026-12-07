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
- The maintainer's GitHub Project board tracks status. Agents cannot edit it; it updates
  automatically when PRs with `Closes #<N>` are merged.

## Tech stack

| Concern            | Choice                                                                    |
|--------------------|---------------------------------------------------------------------------|
| Language / runtime | C# (latest), .NET 11 (`global.json` pins SDK 11.0.100, `latestFeature`)   |
| Browser host       | `Microsoft.NET.Sdk.WebAssembly` (standalone WASM app, `wasm-tools` workload) |
| Rendering          | WebGL2 via thin JS module (`wwwroot/webgl.js`) behind `IGraphicsDevice`   |
| Unit tests         | MSTest (`MSTest.Sdk`, Microsoft.Testing.Platform)                         |
| Browser tests      | Microsoft.Playwright (.NET) + MSTest, headless Chromium                   |
| Coverage           | Microsoft.Testing.Extensions.CodeCoverage + `eng/check-coverage.cs` gate  |
| CI                 | GitHub Actions (`.github/workflows/ci.yml`)                               |
| Packages           | Central package management (`Directory.Packages.props`)                   |

## Repository layout

```
src/Bagger.Core/         Pure C# game/engine logic. NO browser, JS-interop or Web APIs.
  Timing/                FixedTimestep, GameTime
  Input/                 InputBuffer, InputState (keys = KeyboardEvent.code strings); KeyMap (actions → keys,
                         plain data) and ControlInput (per-step analog axes in [−1, 1]); game code reads actions only
  Graphics/              IGraphicsDevice (rendering abstraction), MeshBuilder/Mesh, Camera, GlProjection,
                         SceneLighting, InstanceBatch (per-frame draw list), MeshRegistry, RenderStats
  Diagnostics/           EngineSnapshot (+ JSON) exposed to browser tests; FrameRateCounter (F3 readout)
  Localization/          Translations (embedded tables Translations/<lang>.json) + TextKeys, NumberFormatter,
                         UnitFormatter (SI → metric/imperial), UnitConversion, LocaleDefaults, Localizer
  Settings/              PlayerSettings (language, unit system), SettingsStore (JSON via IKeyValueStore)
  States/                GameStateMachine (Boot → MainMenu → Playing ⇄ Paused) with observable transitions
  Ui/                    Screen system: ScreenStack, Screen + items, NavigationCommand, ScreenKeyMap,
                         ScreenViewModel (+ ScreenJson), UiPresenter (change detection)
  Excavators/            Modular excavator: components as data (records with mount points and joints),
                         ExcavatorDefinition (validated assembly), BuiltInParts, PartsCatalog,
                         ExcavatorKinematics (forward kinematics), Excavator (pose, joints, motion, tool change),
                         Motion (arcade kinematic drive and joint model; tuning lives in the components),
                         PlayArea (keeps the undercarriage on the plane), ExcavatorCamera (chase and cab views),
                         ExcavatorMeshes + ExcavatorRenderer (procedural meshes, built once per device)
  GameShell.cs           Owns loop, game state, settings and screens; routes input; defines main menu,
                         pause, settings and garage screens
  GameLoop.cs, IGame.cs  Host-independent loop driving an IGame (simulates only while Playing)
  GameScene.cs           Current IGame: ground plane + the excavator driven through the KeyMap, its cameras;
                         respawns it from a catalog selection and cycles its tools
src/Bagger.Web/          WASM host: GameHost ([JSExport]), Interop/ ([JSImport]), wwwroot/ (HTML/JS/CSS;
                         ui.js is the generic screen renderer and the corner garage button,
                         storage.js wraps localStorage)
tests/Bagger.Core.Tests/ Unit tests for Bagger.Core (fast, no browser)
tests/Bagger.E2E/        Headless-browser tests; building it publishes Bagger.Web into bin/.../app/
eng/                     Build/CI helper scripts (C# file-based apps: `dotnet run eng/<file>.cs`)
docs/game-design.md      Game vision, gameplay loop and planned systems (direction, not requirements)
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
   and the unit-test fake) instead of calling JS from game code.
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
```

Coverage (the same gate CI enforces: ≥95 % line, ≥90 % branch on Bagger.Core):

```bash
dotnet test --project tests/Bagger.Core.Tests --coverage --coverage-output-format cobertura \
  --coverage-output coverage.cobertura.xml --coverage-settings "$PWD/codecoverage.settings.xml" \
  --results-directory "$PWD/TestResults/unit"
dotnet run eng/check-coverage.cs -- TestResults/unit/coverage.cobertura.xml
```

Browser tests need Chromium. Locally/CI: `pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install chromium`.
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
- [ ] PR opened with the template filled in and `Closes #<issue>`.

## Coding conventions

- Follow `.editorconfig`. File-scoped namespaces, `_camelCase` private fields, nullable enabled.
- Public APIs get XML doc comments (`///`). Comments explain *why*, not *what*.
- Prefer small immutable types (`record`, `readonly record struct`) and pure functions in Core.
- Use `System.Numerics` (`Vector3`, `Matrix4x4`, `Quaternion`) for math. Coordinate system:
  right-handed, Y-up, 1 unit = 1 meter (see the `webgl-rendering` skill).
- Tests: `Method_Scenario_Expectation` names, Arrange/Act/Assert, one behavior per test, no sleeps in
  E2E tests (poll state with `WaitForStateAsync`).
- JavaScript: ES modules, no frameworks, no bundler, no npm dependencies unless an issue asks.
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
5. Run the full Definition of Done locally before pushing.
6. Open a PR to `main` using `.github/pull_request_template.md`. Never merge yourself; the maintainer
   reviews and merges. Address review comments with new commits (no force-push after review starts).

## Skills

Agent skills (agentskills.io format) used in this repo:

- **Project skills** in `.claude/skills/`:
  `issue-to-pr`, `write-issue`, `wasm-interop`, `webgl-rendering`, `e2e-browser-tests`.
- **Official .NET skills** from [dotnet/skills](https://github.com/dotnet/skills), enabled for Claude
  Code via `.claude/settings.json` (plugins `dotnet`, `dotnet-test`, `dotnet11`). Other agents can
  install the same plugins from that marketplace.
