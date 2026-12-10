# Input

How player input reaches the game. Keyboard and gamepad (and later touch, #16) all feed one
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
   gamepad.js poll() ───────►  GameHost.OnFrame ──────►  GameShell.OnFrame(timestamp, GamepadState)
   (one call per frame)                                   ├─ open screen?  GamepadNavigation → NavigationCommand
                                                          ├─ shell action? GamepadMap: Pause, Garage, KeyHelp
                                                          └─ else          GameLoop.SetActions(GamepadMap.Read(…))

 per simulation tick (60 Hz), in GameLoop:
   ActionFrame.Merge( KeyMap.Read(keyboard), gamepad frame )  ──►  IGame.Update(time, actions)
                                                                    └─ GameScene → ControlInput → World.Controls
```

- **Keys** arrive as browser events, at any time. `InputBuffer` collects them between ticks.
- **The gamepad** has no events, so `gamepad.js` reads it once per animation frame. The reading travels with the
  frame call, so the pad adds no extra JS↔.NET call.
- **Each tick** the loop turns both sources into `ActionFrame`s and merges them; the game reads only that.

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
- disconnecting the active pad makes it `Keyboard`.

`ActiveBindings` is the active device's `IInputBindings`: `KeyboardBindings` (keys through `KeyLabels`) or
`GamepadBindings` (inputs through `GamepadLabels`, in the pad's `GamepadStyle`). The key help panel
(`Hud/KeyHelp`) is generated from it, so it always shows what the active device really does. `GameShell` sends
new texts to the page whenever the language, the active device or the pad's style changes.

`EngineSnapshot` reports `activeInputDevice`, `gamepadConnected` and `gamepadStyle` (and `heldKeys` for the
keyboard) for browser tests.

## Extending

- **A new action:** add it to `ControlAction` (at most 32 actions fit `ActionSet`). Bind it in `KeyMap.Default`
  and `GamepadMap.Default`, and add it to the key help layout (`Hud/KeyHelp.Layout`, which a test requires to list
  every action once). If it is an axis, add the axis to `ActionFrame` and `ControlInput`.
- **Rebinding:** pass another `KeyMap` or `GamepadMap` to `GameShell` (and `GameScene`). Both are plain data; a
  remapping screen would only build new maps.
- **A new device (touch, #16):** produce an `ActionFrame` per frame (analog values in [0, 1] per action through
  `ActionFrame.FromValues`), merge it with the gamepad's before `GameLoop.SetActions`, add an `InputDevice` value
  and an `IInputBindings` for its key help, and map its menu input to `NavigationCommand`s.
- **Another button style:** add a `GamepadStyle`, recognize it in `GamepadStyles.FromId` and name the differing
  buttons in `GamepadLabels`.

## Testing

- **Unit tests** (`tests/Bagger.Core.Tests`): `ActionFrameTests` (merge, held threshold, `KeyMap.Read`),
  `GamepadResponseTests` (dead zone and trigger curves), `GamepadStateTests`, `GamepadMapTests` (every row of
  the default layout, styles, labels), `GamepadNavigationTests` (repeat delay, A/B, input held while a screen
  opens) and `GamepadShellTests` (driving, half deflection gives about half the speed, menus, active device,
  connect and disconnect).
- **Browser tests** (`tests/Bagger.E2E/GamepadTests.cs`): Playwright cannot attach real gamepads, so an init
  script replaces `navigator.getGamepads` with a scripted standard pad. The tests control it through
  `window.__testPad` (`connect()`, `disconnect()`, `setAxes([lx, ly, rx, ry])`, `setButton(index, value)`,
  `setId(id)`). Hold a button until the state shows its effect, then release it.
