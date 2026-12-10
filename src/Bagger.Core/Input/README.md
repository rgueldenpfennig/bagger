# Input

How player input reaches the game. Keyboard, gamepad and touch screen all feed one
**device-neutral action layer**: game code and screens never see a key code or a gamepad button, only
**actions** (`ControlAction`) with analog values.

## Overview

```
 Browser                      Bagger.Web                Bagger.Core
 ───────                      ──────────                ───────────
 keydown / keyup ──────────►  GameHost.OnKey ────────►  GameShell.OnKey
                                                          ├─ F3?           frame-rate readout (every state)
                                                          ├─ open screen?  ScreenKeyMap → NavigationCommand
                                                          ├─ shell action? pause, garage, key help
                                                          └─ else          GameLoop.OnKey → InputBuffer
 requestAnimationFrame
   gamepad.js poll() ───────►  GameHost.OnFrame ──────►  GameShell.OnFrame(timestamp, GamepadState, pointers)
   touch.js pointerEvents()                               ├─ open screen?  GamepadNavigation → NavigationCommand
   (one call per frame)                                   ├─ shell action? GamepadMap / touch buttons: Pause, Garage, KeyHelp
                                                          └─ else          GameLoop.SetActions(Merge(GamepadMap.Read(…), TouchControls.Read()))
 resize, rotation ─────────►  GameHost.OnViewport ────►  GameShell.OnViewportChanged(Viewport)
                                                            touch layout, pixel-ratio cap, rotate hint

 per simulation tick (60 Hz), in GameLoop:
   ActionFrame.Merge( KeyMap.Read(keyboard), gamepad frame )  ──►  IGame.Update(time, actions)
                                                                    └─ GameScene → ControlInput → World.Controls
```

- **Keys** arrive as browser events, at any time. `InputBuffer` collects them between ticks.
- **The gamepad** has no events, so `gamepad.js` reads it once per animation frame. The reading travels with the
  frame call, so the pad adds no extra JS↔.NET call.
- **Touches** arrive as pointer events on the canvas. `touch.js` collects them and sends them with the frame call too.
- **Each tick** the loop turns the sources into `ActionFrame`s and merges them; the game reads only that.

## Actions

`ControlAction` lists everything the player can do: the axis pairs (drive, turn, swing, boom, stick, tool) and
the buttons (change tool, camera, garage, pause, key help).

`ActionFrame` is the action layer for one tick:

| Member | Meaning |
|---|---|
| `Drive`, `Turn`, `Swing`, `Boom`, `Stick`, `Tool` | Analog axes in [−1, 1], with the signs of `ControlInput` (positive raises, turns left or extends) |
| `Held` | Actions whose input is down (an analog input counts from `HeldThreshold` = 0.5) |
| `Pressed` | Actions whose input went down since the previous tick (edge-triggered, exactly one tick) |
| `Controls` | The machine's view: the six axes plus the tool-change and camera presses, as a `ControlInput` |

`ActionSet` is the allocation-free bit set behind `Held` and `Pressed`.

A source builds its frame with `ActionFrame.FromValues`. It passes one value in [0, 1] per action, and each axis
is its positive action minus its negative one, so opposing inputs cancel. `ActionFrame.Merge` combines two
sources:

- **Axes:** the value with the larger absolute value wins. A fully pressed key beats a half-deflected stick
  pushed the other way, and a stick alone drives with its partial value.
- **Buttons:** the held and pressed actions of both sources count.

`IGame.Update(GameTime, in ActionFrame)` receives the merged frame. `GameScene` hands `actions.Controls` to its
`PlayerInputSystem`, the input phase of the world (see `World` and `SystemPhase`). The machine scales its target
speeds with the axes, so half a stick gives about half the speed. The simulation stays deterministic: the loop
feeds input only at tick boundaries, never from wall-clock time.

## Keyboard

| Type | Role |
|---|---|
| `InputBuffer` | Collects `keydown`/`keyup` between ticks; ignores auto-repeat; `Consume()` gives one `InputState` per tick |
| `InputState` | Immutable keys held and pressed in one tick (keys are `KeyboardEvent.code`, e.g. `KeyW`, layout-independent) |
| `KeyMap` | Plain data: action → keys (several keys per action allowed). `Read(InputState)` gives the keyboard's `ActionFrame` (held keys give 1, so axes are −1, 0 or +1) |
| `KeyLabels` | Player-readable key names for the key help (`KeyW` → "W", `ArrowUp` → "↑", `Space` → translated) |

`KeyMap.Default` is the arcade layout: WASD drives, Q/E swing, and I J K L U O (or the arrows) work the arm.
The README in the repository root lists it.

## Gamepad

Only pads with the browser's **standard mapping** (`Gamepad.mapping === "standard"`) are used. That covers most
USB and Bluetooth pads, including Xbox and PlayStation pads in Chromium browsers. The first connected standard
pad wins; other pads are ignored.

| Type | Role |
|---|---|
| `GamepadState` | One raw reading: 4 axes (left x, y, right x, y; **y points down**) and 17 button values in [0, 1]. `FromValues` reads the host's flat encoding (empty = no pad); `Disconnected` and `Idle` are the two rest states |
| `GamepadButton` | The 17 standard buttons by index (A, B, X, Y, bumpers, triggers, Back, Start, stick presses, D-pad, Home) |
| `GamepadResponse` | Pure response curves: `RadialDeadZone` (default 0.15, rescaled so the edge gives 0 and full deflection ±1, direction kept) and `Trigger` (dead zone 0.05, linear to 1) |
| `GamepadInput` | What a binding can name: a button, or one direction of a stick (e.g. `LeftStickLeft`) |
| `GamepadMap` | Plain data: action → gamepad inputs, plus the dead zones. `Read(previous, current)` gives the pad's `ActionFrame` (axes from `current`, presses from the change since `previous`); `HasActivity` tells whether the player used the pad |
| `GamepadStyle`, `GamepadStyles` | Which names the pad prints on its buttons: `Standard` (Xbox) or `PlayStation`, recognized from `Gamepad.id` (Sony vendor id `054c`, "DualSense", "DualShock", "PlayStation") |
| `GamepadLabels` | Player-readable input names for the key help in either style ("A" / "✕", "LB" / "L1", "Left stick ←") |

### Default layout: the ISO operator pattern

`GamepadMap.Default` follows the two-joystick layout of real excavators (ISO pattern, ISO 10968), so players
learn the real controls:

| Input (Xbox / PlayStation) | Action |
|---|---|
| Left stick ← → | Swing house left / right |
| Left stick ↑ ↓ | Stick out / in |
| Right stick ↑ ↓ | Boom lower / raise |
| Right stick ← → | Tool curl / dump |
| RT / R2, LT / L2 (analog) | Drive forward / backward |
| RB / R1, LB / L1 | Turn right / left |
| Y / △ | Change tool |
| X / □ | Camera mode |
| Back / Create | Garage |
| Start / Options | Pause |

The key help has no gamepad input by default, but the map can bind one (any `ControlAction` can be bound).

### Reading a pad in the browser

`wwwroot/gamepad.js` is a raw primitive with no game logic:

- `poll()` returns the first standard pad as `[4 axes, 17 button values]`, or `[]` when there is none. A button's
  value is its analog value, or 1 when the browser only reports it as pressed.
- `takeIdChange()` returns the pad's `Gamepad.id` only when it changed since the last call (`''` once the pad is
  gone), and `null` otherwise. That way a frame normally passes no string.

`main.js` calls `GameHost.OnFrame(timestamp, gamepad.poll(), gamepad.takeIdChange())` once per animation frame.
`GameHost` forwards a changed id to `GameShell.IdentifyGamepad`, then calls `GameShell.OnFrame` with
`GamepadState.FromValues`. Connecting and disconnecting are picked up by polling: an empty reading is
`GamepadState.Disconnected`. Chromium only shows a pad to the page after one of its buttons was pressed.

## Touch

On phones and tablets the game shows on-screen controls with the gamepad's layout. Everything but drawing and
collecting pointer events is in Core:

| Type | Role |
|---|---|
| `PointerInput` | One pointer event: `pointerId`, `PointerPhase` (down, move, up, cancel), position in CSS pixels, `PointerKind` (mouse, pen, touch). `Decode` reads the host's flat encoding (5 numbers per event) |
| `TouchLayout` | Where each `TouchControlId` sits for a viewport size, in CSS pixels: the left joystick in the lower left corner with the ⇄ mode button next to it, the right joystick in the lower right corner with the tool and camera buttons, garage and pause in the upper right corner. Joystick radius 20 % of the shorter side (48 to 88 px), buttons 80 × 48 px; nothing is smaller than 44 px, nothing overlaps, and the top left stays free for the HUD. `HitTest` finds the control under a touch (joysticks are round) |
| `TouchJoystick` | Pure joystick math: `Offset` (finger to center in radii, clamped to the radius) and `Deflection` (the gamepad's radial dead zone, 0.15, with y turned up) |
| `TouchControls` | Pointer capture and the action mapping. A touch going down on a free control is bound to it until it is released: it moves a joystick, presses a button once, or switches the `TouchMode`. A touch that starts on nothing, or on a control another touch holds, controls nothing, even when it slides onto a control. `Read()` gives the `ActionFrame` |
| `TouchMode` | `Work`: the left joystick swings (← →) and moves the stick (↑ out, ↓ in), as on the gamepad. `Drive`: it drives (↑ forward, ↓ backward) and steers (← →). The right joystick always moves boom (↑ lower, ↓ raise) and tool (← curl, → dump) |
| `TouchView`, `TouchLayoutView`, `TouchJson` | What `touch.js` draws: knobs and held controls as plain numbers (only when changed), layout and translated labels as JSON (only when the viewport, the mode or the language changed) |

`wwwroot/touch.js` is a raw primitive: it records `pointerdown`/`move`/`up`/`cancel` on the canvas as
`[pointerId, phase, x, y, kind]` and draws the controls where Core puts them. The drawn controls have
`pointer-events: none`, so every touch lands on the canvas, and canvas and controls use `touch-action: none`, so the
browser does not scroll or zoom.

**Visibility:** the controls are shown while the touch screen is the active device, the game is playing and no modal
screen is open. While they are shown, the key help is hidden (it would cover the right joystick; the controls are
labeled) and so is the corner garage button (they have their own). Hidden controls hold no touch.

**Viewport:** `main.js` reports the window's size, `devicePixelRatio` and whether the primary pointer is coarse
(`Viewport`) at start, on resize and rotation and when the pixel ratio changes. `GameShell.OnViewportChanged` lays the
controls out again, renders at the device's ratio capped at 2 (`PixelRatio.Effective`, through
`IGraphicsDevice.PixelRatio`), and on a touch screen held upright (`Viewport.NeedsRotation`) pauses a running game and
shows the `rotate` screen until the device is turned sideways. The pause screen stays, so play resumes when the player
taps Resume.

## The shell: screens, shell actions and the game

`GameShell` decides where input goes. It is the only place that knows both devices.

- **A modal screen is open** (menus, pause, garage): input navigates it and never reaches the game.
  - Keyboard: `ScreenKeyMap` maps arrows, Tab, Enter/Space and Escape to `NavigationCommand`s. Held arrows repeat
    with the browser's key repeat.
  - Gamepad: `Ui/GamepadNavigation` maps the D-pad or the left stick (past 0.5, main direction) to Up/Down/Left/
    Right, A to Confirm and B to Back. A held direction acts at once, again after 400 ms and then every 120 ms;
    A and B act once per press.
  - The garage inputs (`M`, Back/Create) also close the garage.
- **Playing, no screen open:** the shell handles its own actions first: Pause, Garage and KeyHelp. Everything
  else goes to the loop. (`F3`, the frame-rate readout, works in every state.)
- **Edges across screens:** the shell keeps the last gamepad reading every frame, menus included.
  `GamepadNavigation` is updated every frame too (inactive while no screen is open). So a button or stick that is
  held while a screen opens or closes acts only after it was released, e.g. Y held while resuming does not
  change the tool.
- **Releasing input:** `GameLoop.ReleaseKeys` clears both the keyboard and the gamepad frame, for example when a
  menu opens or the page loses focus. While a screen is open the loop gets `ActionFrame.None` from the gamepad.
- **Presses between ticks:** the loop keeps a gamepad press until the next tick, even when a frame runs no tick,
  so no press is lost or applied twice.

### Active device and the key help

`GameShell.ActiveDevice` is the device that last produced input:

- a key going down makes it `Keyboard`;
- a gamepad button going down, or a stick or trigger **leaving** its dead zone, makes it `Gamepad`
  (`GamepadMap.HasActivity`). A pad that is connected but untouched, or a stick held still, never takes over;
- a finger touching the canvas makes it `Touch` (mouse and pen do not). In play, that touch only reveals the controls;
- disconnecting the active pad makes it `Keyboard`.

`ActiveBindings` is the active device's `IInputBindings`: `KeyboardBindings` (keys through `KeyLabels`) or
`GamepadBindings` (inputs through `GamepadLabels`, in the pad's `GamepadStyle`). The touch screen has no key help, so
it keeps the keyboard's. The key help panel
(`Hud/KeyHelp`) is generated from it, so it always shows what the active device really does. `GameShell` sends
new texts to the page whenever the language, the active device or the pad's style changes.

`EngineSnapshot` reports `activeInputDevice`, `gamepadConnected` and `gamepadStyle` (and `heldKeys` for the
keyboard), `touchControlsVisible`, `touchMode` (`work` or `drive`) and `pixelRatio` for browser tests.

## Extending

- **A new action:** add it to `ControlAction` (at most 32 actions fit `ActionSet`). Bind it in `KeyMap.Default`
  and `GamepadMap.Default`, and add it to the key help layout (`Hud/KeyHelp.Layout`, which a test requires to list
  every action once). If it is an axis, add the axis to `ActionFrame` and `ControlInput`.
- **Rebinding:** pass another `KeyMap` or `GamepadMap` to `GameShell` (and `GameScene`). Both are plain data; a
  remapping screen would only build new maps.
- **A new device:** produce an `ActionFrame` per frame (analog values in [0, 1] per action through
  `ActionFrame.FromValues`), merge it with the others before `GameLoop.SetActions`, add an `InputDevice` value
  and an `IInputBindings` for its key help, and map its menu input to `NavigationCommand`s (touch needs none: menus
  are tapped).
- **A new touch control:** add a `TouchControlId`, place it in `TouchLayout.Create` (the layout tests check size,
  overlap and the HUD area for several viewports), give it an action in `TouchControls.ActionFor` and a label in
  `TouchLayoutView`.
- **Another button style:** add a `GamepadStyle`, recognize it in `GamepadStyles.FromId` and name the differing
  buttons in `GamepadLabels`.

## Testing

- **Unit tests** (`tests/Bagger.Core.Tests`): `ActionFrameTests` (merge, held threshold, `KeyMap.Read`),
  `GamepadResponseTests` (dead zone and trigger curves), `GamepadStateTests`, `GamepadMapTests` (every row of
  the default layout, styles, labels), `GamepadNavigationTests` (repeat delay, A/B, input held while a screen
  opens) and `GamepadShellTests` (driving, half deflection gives about half the speed, menus, active device,
  connect and disconnect). Touch: `TouchControlsTests` (joystick math, pointer capture, multi-touch, Drive/Work,
  layout for several viewports, `PointerInput.Decode`), `TouchShellTests` (visibility, buttons, rotate hint, pixel
  ratio, layout updates) and `ViewportTests` (the pixel-ratio cap).
- **Browser tests** (`tests/Bagger.E2E/GamepadTests.cs`): Playwright cannot attach real gamepads, so an init
  script replaces `navigator.getGamepads` with a scripted standard pad. The tests control it through
  `window.__testPad` (`connect()`, `disconnect()`, `setAxes([lx, ly, rx, ry])`, `setButton(index, value)`,
  `setId(id)`). Hold a button until the state shows its effect, then release it.
- **Browser tests** (`tests/Bagger.E2E/TouchTests.cs`): an emulated phone (844 × 390, touch, mobile, pixel ratio 3).
  Taps use Playwright's touchscreen; drags dispatch touch `PointerEvent`s on the canvas, two at once with different
  `pointerId`s; `SetViewportSizeAsync(390, 844)` turns the phone upright.
