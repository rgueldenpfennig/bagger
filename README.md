# Bagger

An arcade 3D excavator simulation for the browser, written in C# and compiled to WebAssembly with
.NET 11 (no Blazor). Rendering uses WebGL2.

> **Status:** engine foundation (game loop, input, test harness), a lit, flat-shaded 3D scene
> rendered with WebGL2 showing a modular excavator (tracked or wheeled, bucket or ditch bucket)
> on a ground plane, and a main menu, pause screen (`Escape` or `P` pauses), settings screen
> (English/German, metric/imperial units) and garage (`M` or the corner button) to respawn the
> excavator with another configuration. `F3` shows or hides the frame rate.
> Gameplay is defined and delivered issue by issue.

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

Agent and contributor instructions: [AGENTS.md](AGENTS.md).
Where the game is heading: [docs/game-design.md](docs/game-design.md).

## Project structure

| Path                     | Purpose                                                     |
|--------------------------|-------------------------------------------------------------|
| `src/Bagger.Core`        | Host-independent engine and game logic (unit-tested)        |
| `src/Bagger.Web`         | WebAssembly host: JS interop, WebGL2, HTML page             |
| `tests/Bagger.Core.Tests`| MSTest unit tests                                           |
| `tests/Bagger.E2E`       | Playwright browser tests against the published app          |
| `eng/`                   | Build/CI helper scripts                                     |
| `docs/`                  | Game design concept (vision, gameplay loop, roadmap)        |
| `.claude/skills/`        | Agent skills for this project                               |
