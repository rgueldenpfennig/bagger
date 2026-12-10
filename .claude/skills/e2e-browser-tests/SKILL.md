---
name: e2e-browser-tests
description: >
  Write, run and debug the headless-browser integration tests in tests/Bagger.E2E (Microsoft.Playwright
  for .NET + MSTest against the published WASM app). USE FOR: adding an E2E test, exposing new state
  to tests via window.bagger, keyboard/mouse simulation, pixel checks, flaky or timing-out browser
  tests, running E2E tests in CI or sandboxed containers.
  DO NOT USE FOR: pure logic tests (write MSTest unit tests in Bagger.Core.Tests).
---

# Browser (E2E) tests

## How it works

- Building `tests/Bagger.E2E` publishes `src/Bagger.Web` (trimmed, like production) into
  `bin/<Configuration>/net11.0/app/wwwroot`.
- `E2EEnvironment` (`[AssemblyInitialize]`) serves that folder with an in-process Kestrel server on a
  random port (`StaticAppServer`) and launches one headless Chromium.
- When the website is built (`site/dist`, or `BAGGER_E2E_SITE_PATH`), the same server also serves it
  at `/bagger/` with the published game at `/bagger/play/`, as GitHub Pages does. Website tests derive
  from `WebsiteTest` (`WebsiteTests.cs`); they are inconclusive locally without a built site and fail
  in CI (`CI=true`). Build it with `npm ci && npm run build` in `site/`.
- Each test class derives from `BrowserTest`: a fresh browser context and page per test; console
  errors, uncaught exceptions and HTTP ≥ 400 responses are collected in `PageErrors`; a screenshot is
  attached to the test results on failure.

## Writing a test

```csharp
[TestClass]
public sealed class CameraTests : BrowserTest
{
    [TestMethod]
    public async Task ArrowLeft_RotatesCamera()
    {
        await OpenGameAsync();                       // boots, clicks "Free play", waits for Playing
        var before = await GetStateAsync();

        await Page.Keyboard.DownAsync("ArrowLeft");

        await WaitForStateAsync(s => s.CameraYaw > before.CameraYaw);   // poll, never sleep
        Assert.IsEmpty(PageErrors, string.Join('\n', PageErrors));
    }
}
```

Rules:
- The app boots into the main menu. `OpenGameAsync()` starts free play so the simulation runs;
  use `OpenMainMenuAsync()` to test the menu itself. `LoadLevelAsync("test-slope")` then switches the
  level through the pause menu, like a player (snapshot field `level`). Snapshot fields `gameState`, `screens` and
  `focusedItem` show where the player is.
- **No fixed sleeps.** Poll engine state with `WaitForStateAsync`, or use Playwright's auto-waiting
  locators (`Page.GetByTestId(...)`).
- After an action that navigates (a click or Enter on a link), assert the new URL with
  `Assertions.Expect(Page).ToHaveURLAsync(...)` (website tests: `ExpectSitePageAsync`), not
  `Page.WaitForURLAsync`: that checks the URL before it listens for the navigation, so a navigation
  committing in between is missed and the test times out on a busy runner.
- Observe the game through `window.bagger.getState()` (`EngineSnapshot`). To expose new state:
  add a property to `Bagger.Core.Diagnostics.EngineSnapshot`, fill it in `GameLoop.Snapshot()` (or
  `GameShell.Snapshot()` for game state and screens),
  unit-test the JSON contract in `EngineSnapshotJsonTests`, and mirror it in `EngineState`
  (`tests/Bagger.E2E/BrowserTest.cs`).
- To check that something *happened* (a spawn, a tool change, a joint hitting its limit), look for
  its game event in `recentEvents` (the last 32 delivered events as `{tick, type}`). Compare ticks
  with a state read before the action, since older events of the same type may still be listed.
- Give HTML elements `data-testid` attributes and select them with `GetByTestId`. Screens and items
  get theirs automatically: `screen-<id>` and `item-<screen>-<item>`; an option group's options add
  `-<index>`, a slider's parts `-decrease`, `-value` and `-increase`.
- Keys are `KeyboardEvent.code` values (`KeyW`, `ArrowLeft`, `Space`).
- Playwright cannot attach gamepads. `GamepadTests` adds an init script that replaces
  `navigator.getGamepads` with a scripted standard pad (`window.__testPad.connect()`, `setAxes`,
  `setButton`, `disconnect()`); hold a button until the state shows its effect, then release it.
- Touch: derive from `TouchTestBase` (`TouchTests.cs`), an emulated phone (`HasTouch`, `IsMobile`,
  844 × 390, `DeviceScaleFactor` 3). Taps go through `Page.Touchscreen.TapAsync` (or `TapAsync` on a
  locator); drags dispatch `PointerEvent`s with `pointerType: 'touch'` and distinct `pointerId`s on the
  canvas (`DragStickAsync`, `PointerAsync`), which is where the game listens. Find controls by
  `data-testid="touch-<id>"` (`left-stick`, `right-stick`, `mode`, `change-tool`, `camera`, `garage`,
  `pause`). `Page.SetViewportSizeAsync` rotates the phone. `HasTouch` alone makes `(pointer: coarse)`
  match, so a portrait viewport with touch shows the rotate hint.
- Full screen (`FullscreenTests.cs`): headless Chromium enters and leaves it for real, and every
  Playwright call (`EvaluateAsync` included) counts as a user gesture, so it grants every request.
  Simulate a refusal or a browser without support with an init script (`requestFullscreen` returning
  a rejected promise, `fullscreenEnabled` false); `document.exitFullscreen()` from the page stands in
  for the browser's own exit gesture.
- The browser locale defaults to `en-US` (English, imperial). Override `Locale` (e.g. `"de-DE"`) or
  `Viewport` in a test class to test other languages or screen sizes. Assert visible texts in the
  language the test sets; each context starts with empty `localStorage`, so saved settings never leak
  between tests.
- Sound (`audio` in the snapshot): audio is `Locked` until the first user gesture; click an empty
  spot (`Page.Mouse.ClickAsync(8, 8)`) and wait for `Running` before expecting sounds. Short sounds
  show in `outputLevel` only for a few frames, so sample it in the page every frame
  (`AudioTests.StartLevelProbeAsync`). Headless Chromium renders audio (muted) for real.
- Tests run in parallel (method level); never share mutable state between tests. A test that depends
  on frame timing (e.g. the output level) gets `[DoNotParallelize]`, so it runs alone after the rest.
- CI renders WebGL in software, and with 8 workers a page can drop to about 1 frame/s. To check that
  something does *not* happen, wait for only a few frames (2–3), plus some elapsed time if browser events
  matter (`KeyboardFocus_IsNotPulledBackByARestingMouse`), not for 10 frames within the default 10 s. To try a test at that speed, wrap `requestAnimationFrame` in an init script
  (`cb => setTimeout(() => raf(cb), 1000)`), and remove it again.
- Keep each test focused on one user-visible behavior; logic details belong in unit tests.

## Running

```bash
dotnet test --project tests/Bagger.E2E                  # builds, publishes and runs
dotnet test --project tests/Bagger.E2E --filter "FullyQualifiedName~InputTests"
```

Chromium:
- Developer machines and CI: `pwsh tests/Bagger.E2E/bin/Debug/net11.0/playwright.ps1 install --with-deps chromium`
  (`--with-deps` installs system libraries with apt; on Arch, Fedora and other distributions leave it out
  and follow the README section "Browser tests: Chromium for Playwright").
- Sandboxed containers with a preinstalled browser but no download access (Claude Code cloud):
  `export BAGGER_E2E_CHROMIUM_PATH=/opt/pw-browsers/chromium`.

## Debugging failures

- Read the failure message first: `PageErrors` lists console errors and failed requests.
- Screenshots: `TestResults/**/<TestName>.png`.
- To watch a run locally, temporarily set `Headless = false` in `E2EEnvironment` (do not commit).
- Boot timeout on `body[data-ready='true']`: usually a JS error during startup or an unregistered
  `[JSImport]` module. Check `PageErrors` and `main.js`.
- Trimming problems only show up here (published build): look for `MissingMethodException` or
  JSON errors in `PageErrors`.
