// Gamepad polling for main.js's frame callback. The Gamepad API has no input events, so the pad is read once per
// animation frame and handed to C# together with the frame (one interop call). Raw values only: dead zones, the
// action mapping and menu navigation live in C# (Bagger.Core.Input).

const AXES = 4; // standard mapping: left stick x, y, right stick x, y (y points down)
const BUTTONS = 17; // standard mapping: A, B, X, Y, LB, RB, LT, RT, Back, Start, L3, R3, D-pad ↑ ↓ ← →, Home
const none = [];
const values = new Array(AXES + BUTTONS).fill(0); // reused every frame
let currentId = ''; // Gamepad.id of the pad poll() read last ('' for none)
let reportedId = '';

/**
 * Reads the first connected gamepad with the `standard` mapping: its 4 axes followed by its 17 button values (missing
 * ones 0), or an empty array when there is none. The array is reused; C# copies it during the call.
 */
export function poll() {
  const pads = navigator.getGamepads?.() ?? [];
  for (const pad of pads) {
    if (pad && pad.connected && pad.mapping === 'standard') {
      currentId = pad.id ?? '';
      for (let i = 0; i < AXES; i++) {
        values[i] = pad.axes[i] ?? 0;
      }
      for (let i = 0; i < BUTTONS; i++) {
        const button = pad.buttons[i];
        values[AXES + i] = button ? Math.max(button.value ?? 0, button.pressed ? 1 : 0) : 0;
      }
      return values;
    }
  }
  currentId = '';
  return none;
}

/**
 * The id (`Gamepad.id`, e.g. "DualSense Wireless Controller (… Vendor: 054c …)") of the pad the last poll() read when
 * it differs from the one reported before ('' once the pad is gone), else null; C# picks the button names from it.
 * Sent with the frame only on change, so a frame normally passes no string.
 */
export function takeIdChange() {
  if (currentId === reportedId) {
    return null;
  }
  reportedId = currentId;
  return currentId;
}
