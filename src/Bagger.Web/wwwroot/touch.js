// Touch controls: collects pointer events for main.js's frame callback and draws the on-screen joysticks and buttons for
// C# (Bagger.Web.Interop.TouchInterop). Raw input and display only: which control a finger works, the joystick math, the
// Drive/Work mapping, the layout and when the controls show all live in C# (Bagger.Core.Input.TouchControls).
// The drawn controls never catch pointer events (see main.css): every touch lands on the canvas and C# hit-tests it.

const PHASES = { pointerdown: 0, pointermove: 1, pointerup: 2, pointercancel: 3 };
const KINDS = { mouse: 0, pen: 1, touch: 2 }; // anything else counts as a mouse
const events = []; // pointerId, phase, x, y, kind per event, since the last frame

let layer = null;
let controls = []; // { node, bit, knob, radius } per control; knob and radius only for joysticks
let leftStick = null;
let rightStick = null;

/** Binds the module to the layer the controls are drawn in and listens for pointer events on the game canvas. */
export function attach({ layer: element, canvas }) {
  layer = element;
  for (const [type, phase] of Object.entries(PHASES)) {
    canvas.addEventListener(type, (e) => {
      events.push(e.pointerId, phase, e.clientX, e.clientY, KINDS[e.pointerType] ?? 0);
    });
  }
}

/** The pointer events since the last frame, flat (pointerId, phase, x, y, kind each; CSS pixels). C# copies them. */
export function pointerEvents() {
  return events;
}

/** Forgets the pointer events once C# has them. */
export function clearPointerEvents() {
  events.length = 0;
}

/** Rebuilds the controls from `json` (Bagger.Core.Input.TouchJson): positions in CSS pixels, labels translated. */
export function setLayout(json) {
  const view = JSON.parse(json);
  layer.dataset.mode = view.mode;
  controls = view.controls.map((control) => {
    const node = document.createElement('div');
    node.className = control.joystick ? 'touch-stick' : 'touch-button';
    node.setAttribute('data-testid', `touch-${control.id}`);
    node.dataset.active = 'false';
    Object.assign(node.style, {
      left: `${control.x}px`,
      top: `${control.y}px`,
      width: `${control.width}px`,
      height: `${control.height}px`,
    });
    const label = document.createElement('span');
    label.className = 'touch-label';
    label.textContent = control.label;
    node.append(label);
    const entry = { id: control.id, node, bit: control.bit, knob: null, radius: Math.min(control.width, control.height) / 2 };
    if (control.joystick) {
      entry.knob = document.createElement('div');
      entry.knob.className = 'touch-knob';
      entry.knob.setAttribute('data-testid', `touch-${control.id}-knob`);
      node.append(entry.knob);
    }
    return entry;
  });
  leftStick = controls.find((control) => control.id === 'left-stick') ?? null;
  rightStick = controls.find((control) => control.id === 'right-stick') ?? null;
  layer.replaceChildren(...controls.map((control) => control.node));
}

/**
 * Shows or hides the controls, moves the knobs (offsets in joystick radii, y down) and marks the controls a finger
 * holds (`active`: one bit per control).
 */
export function update(visible, leftX, leftY, rightX, rightY, active) {
  layer.hidden = !visible;
  moveKnob(leftStick, leftX, leftY);
  moveKnob(rightStick, rightX, rightY);
  for (const control of controls) {
    control.node.dataset.active = String((active & control.bit) !== 0);
  }
}

function moveKnob(stick, x, y) {
  if (stick) {
    stick.knob.style.transform = `translate(calc(-50% + ${x * stick.radius}px), calc(-50% + ${y * stick.radius}px))`;
  }
}
