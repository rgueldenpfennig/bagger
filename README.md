# Bagger

An arcade 3D excavator simulation for the browser, written in C# and compiled to WebAssembly with
.NET 11 (no Blazor). Rendering uses WebGL2.

**Play it now:** https://rgueldenpfennig.github.io/bagger/ (the website, with the latest release at
[`/play/`](https://rgueldenpfennig.github.io/bagger/play/)).

> **Status:** engine foundation (game loop, input, test harness), a lit, flat-shaded 3D scene
> rendered with WebGL2 showing a modular excavator (tracked or wheeled, bucket or ditch bucket)
> on deformable soil terrain, and a main menu, pause screen (`Escape` or `P` pauses), settings screen
> (English/German, metric/imperial units) and garage (`M` or the corner button) to respawn the
> excavator with another configuration. The pause screen's **Levels** menu switches between flat
> ground, a test slope and a test pit. `F3` shows or hides the frame rate. A HUD shows the tool,
> ground speed and camera view, and a key table in the lower right corner lists all controls
> (`H` shows or hides it). The excavator can be driven and operated on 64 m × 64 m of soil, and
> it tilts with the ground under its tracks or wheels (see Controls below).
> Gameplay is defined and delivered issue by issue.

## Controls

All functions work at the same time; the right-hand cluster works like a joystick.

| Action                        | Keys                                       |
|-------------------------------|--------------------------------------------|
| Drive forward / backward      | `W` / `S`                                  |
| Turn left / right             | `A` / `D`                                  |
| Swing house left / right      | `Q` / `E`                                  |
| Boom raise / lower            | `I` / `K` (also `↑` / `↓`)                 |
| Stick in / out                | `J` / `L` (also `←` / `→`)                 |
| Tool curl / dump              | `U` / `O`                                  |
| Change tool                   | `T` (only while the arm is still)          |
| Camera: chase / cab           | `C`                                        |
| Garage                        | `M`                                        |
| Pause / back                  | `Escape`, `P`                              |
| Show / hide the key table     | `H`                                        |

## Quick start

Prerequisites: [.NET 11 SDK](https://dotnet.microsoft.com/download), then:

```bash
dotnet workload install wasm-tools
```

Run the game locally (http://localhost:5080):

```bash
dotnet run --project src/Bagger.Web
```

Run all tests (unit + headless browser):

```bash
dotnet test
```

The first browser-test run needs Chromium for Playwright:

```bash
dotnet build && pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install chromium
```

## How this repository is developed

Requirements are written as GitHub issues (template: *Feature / iteration*). An AI agent (or a
human) implements each issue on its own branch and opens a pull request; the maintainer reviews and
merges it. CI (`.github/workflows/ci.yml`) builds, checks formatting, enforces coverage on the core
library, runs the browser tests, and uploads a playable build as an artifact.

## Releases

Every merge to `main` that changes the game (`src/**`, `global.json`, `Directory.Build.props`,
`Directory.Packages.props`) and passes CI becomes a numbered release: a `vX.Y.Z` tag and a GitHub
Release with notes and `bagger-web-vX.Y.Z.zip` (the tested, published `wwwroot`). The main menu shows
the version. The version is calculated from the
[Conventional Commits](https://www.conventionalcommits.org) since the last release, and **every commit
counts**, not just the pull request title: one `feat` gives a new minor version, anything else a patch,
and a breaking change (`feat!:`, `BREAKING CHANGE:`) a minor version before 1.0 and a major one after.
The notes link each change to its pull request.
Builds that are not releases show `<next>-dev+<commit>` (`0.0.0-dev+<commit>` locally). Details:
[AGENTS.md](AGENTS.md#releases).

Agent and contributor instructions: [AGENTS.md](AGENTS.md).
Where the game is heading: [docs/game-design.md](docs/game-design.md).

## Project structure

| Path                     | Purpose                                                     |
|--------------------------|-------------------------------------------------------------|
| `src/Bagger.Core`        | Host-independent engine and game logic (unit-tested)        |
| `src/Bagger.Web`         | WebAssembly host: JS interop, WebGL2, HTML page             |
| `tests/Bagger.Core.Tests`| MSTest unit tests                                           |
| `tests/Bagger.E2E`       | Playwright browser tests against the published app          |
| `eng/`                   | Build/CI helper scripts (coverage gate, next version)       |
| `docs/`                  | Game design concept (vision, gameplay loop, roadmap)        |
| `site/`                  | The website (Astro) on GitHub Pages, see [AGENTS.md](AGENTS.md#website) |
| `tools/sound-lab/`       | Dev tool to tune the synthesized sounds by ear, see its [README](tools/sound-lab/README.md) |
| `.claude/skills/`        | Agent skills for this project                               |
