# Bagger

An arcade 3D excavator simulation for the browser, written in C# and compiled to WebAssembly with
.NET 11 (no Blazor). Rendering uses WebGL2.

**Play it now:** https://rgueldenpfennig.github.io/bagger/ (the website, with the latest release at
[`/play/`](https://rgueldenpfennig.github.io/bagger/play/)).

> **Status:** engine foundation (game loop, input, test harness), a lit, low-poly 3D scene
> rendered with WebGL2 showing a modular excavator (tracked or wheeled, bucket or ditch bucket)
> on deformable soil terrain, and a main menu, pause screen (`Escape` or `P` pauses), settings screen
> (English/German, metric/imperial units, master and effects volume, sound on/off) and garage (`M` or the corner button) to respawn the
> excavator with another configuration. The pause screen's **Levels** menu switches between flat
> ground, a test slope and a test pit. `F3` shows or hides the frame rate. A HUD shows the tool,
> ground speed and camera view, and a key table in the lower right corner lists all controls of the
> active input device (`H` shows or hides it). The excavator can be driven and operated on 64 m × 64 m
> of soil, and it tilts with the ground under its tracks or wheels (see Controls below). It digs:
> pulling or curling the bucket through the soil with its opening leading fills it, the soil stops a
> bucket pushed in back-first, too slowly or full, a bucket tilted past horizontal above the ground
> dumps its soil as a pile, and pit walls and piles slump to about 35°. It sounds like a machine: the diesel engine idles and
> revs up with the controls, the hydraulics whine while the arm moves and strain at the end of a
> cylinder's stroke, and the tyres roll while it drives (the tracks are silent for now). Keyboard, gamepad and touch screen work side by side;
> the gamepad and the on-screen touch joysticks use the two-joystick layout of real excavators.
> Phones and tablets are played in landscape.
> Gameplay is defined and delivered issue by issue.

## Controls

All functions work at the same time; the right-hand cluster works like a joystick. A gamepad with
the browser's standard mapping (most USB and Bluetooth pads) follows the **ISO operator pattern** of
real excavators (ISO 10968): the left stick swings and moves the stick, the right stick moves the boom
and the tool. Its sticks and triggers are analog. Whichever device was used last is active, and the
key table shows its controls.

| Action                        | Keys                                       | Gamepad                         |
|-------------------------------|--------------------------------------------|---------------------------------|
| Drive forward / backward      | `W` / `S`                                  | `RT` / `LT` (analog)            |
| Turn left / right             | `A` / `D`                                  | `LB` / `RB`                     |
| Swing house left / right      | `Q` / `E`                                  | Left stick ← / →                |
| Boom raise / lower            | `I` / `K` (also `↑` / `↓`)                 | Right stick ↓ / ↑               |
| Stick in / out                | `J` / `L` (also `←` / `→`)                 | Left stick ↓ / ↑                |
| Tool curl / dump              | `U` / `O`                                  | Right stick ← / →               |
| Change tool                   | `T` (only while the arm is still and the bucket empty) | `Y`                 |
| Camera: chase / cab           | `C`                                        | `X`                             |
| Garage                        | `M`                                        | Back / View                     |
| Pause / back                  | `Escape`, `P`                              | Start / Menu; `B` goes back     |
| Show / hide the key table     | `H`                                        | –                               |

The main menu and the pause screen offer *Full screen* (an alternative to `F11`). In full screen the
browser takes `Escape` to leave full screen, so pause with `P`.

### Touch (phones and tablets)

Tap the game and on-screen controls appear, laid out like the two joysticks in a real cab (a key or
the gamepad hides them again):

| Control                     | Action                                                                  |
|-----------------------------|-------------------------------------------------------------------------|
| Left joystick (*Work*)      | Swing house ← / →, stick out ↑ / in ↓ (like the gamepad's left stick)   |
| Left joystick (*Drive*)     | Drive forward ↑ / backward ↓, turn ← / →                                |
| Right joystick              | Boom lower ↑ / raise ↓, tool curl ← / dump → (like the right stick)     |
| ⇄ *Work* / *Drive*          | Switches what the left joystick does                                    |
| *Tool*, *Camera*            | Change tool, camera view                                                |
| *Garage*, *Pause*           | Open the garage, pause                                                  |

Both joysticks and a button work at the same time; a finger stays on the control it started on until it
lets go. Menus work by tapping. Held upright, the game pauses and asks to turn the device sideways.
Held sideways, the main menu and the pause screen offer *Full screen*, which hides the browser's address
bar and system bars (*Exit full screen* or the browser's own back gesture leaves it). iPhone Safari allows
full screen only for videos, so the button is not shown there.

In menus, the D-pad or the left stick moves the focus (held, it repeats), `A` confirms and `B` goes
back. The table uses Xbox names; the buttons sit in the same places on every pad. On a PlayStation
pad (DualSense, DualShock) the key table shows its own names: `A` is ✕, `B` ○, `X` □, `Y` △,
`LB`/`RB` are `L1`/`R1`, `LT`/`RT` are `L2`/`R2`, Back is Create and Start is Options.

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

### Browser tests: Chromium for Playwright

The browser tests (`tests/Bagger.E2E`) drive the game in headless Chromium with
[Playwright for .NET](https://playwright.dev/dotnet/). Playwright comes with the NuGet package (no npm);
the browser is installed once, and again only when the `Microsoft.Playwright` version changes. The
install script is PowerShell; without `pwsh`, get it with `dotnet tool install --global PowerShell`.

**Default (Windows, macOS, Debian, Ubuntu):** build, then install Chromium and the system libraries it
needs (on Linux this uses `sudo apt-get`):

```bash
dotnet build
pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install --with-deps chromium
```

**Other Linux distributions (Arch, Fedora, …):** `--with-deps` only knows Ubuntu's packages, so install
the browser without it:

```bash
dotnet build
pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install chromium
```

Playwright may warn *Host system is missing dependencies* and name Ubuntu packages (e.g. `libicu74`,
`libxml2`): it looks for Ubuntu's library file names, and your distribution may have the same libraries
in newer versions. If the tests run, ignore the warning (`PLAYWRIGHT_SKIP_VALIDATE_HOST_REQUIREMENTS=1`
silences it). If Chromium fails with *error while loading shared libraries*, install the package that
holds the missing library with your package manager (Arch: `pacman -F <library>` finds it). On Arch the
usual set is:

```bash
sudo pacman -S --needed nss alsa-lib at-spi2-core libcups libxkbcommon libxcomposite libxdamage libxrandr libdrm mesa pango cairo
```

**Use a Chromium you already have** (e.g. your distribution's package, or where downloads are blocked):
point the tests at it instead of installing Playwright's build. Your version may differ from the one
Playwright expects, so suspect it first when a test fails only on your machine.

```bash
export BAGGER_E2E_CHROMIUM_PATH=/usr/bin/chromium
```

Run only the browser tests, or one test class:

```bash
dotnet test --project tests/Bagger.E2E
dotnet test --project tests/Bagger.E2E --filter "FullyQualifiedName~AudioTests"
```

The website tests (`Website*Tests`) are skipped until the site is built (`npm run build` in `site/`,
see [Website](AGENTS.md#website)).

## Documentation

- [`docs/game-design.md`](docs/game-design.md): vision, gameplay loop and planned systems.
- [`src/Bagger.Core/Graphics/README.md`](src/Bagger.Core/Graphics/README.md): the graphics and
  rendering pipeline, from the browser's animation frame to WebGL2 draw calls.
- [`AGENTS.md`](AGENTS.md): architecture rules, commands and workflow for contributors and AI agents.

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
