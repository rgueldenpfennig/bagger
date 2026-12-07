// Boots the .NET WebAssembly runtime and wires the browser (WebGL canvas, UI overlay, keyboard, focus,
// animation frames) to the C# game shell. Keep this file thin: game logic belongs in C# (Bagger.Core).
import { dotnet } from './_framework/dotnet.js';
import * as webgl from './webgl.js';
import * as ui from './ui.js';

const status = document.getElementById('status');
const canvas = document.getElementById('game-canvas');
ui.attach(document.getElementById('ui-overlay'), canvas);

if (!webgl.attach(canvas)) {
  status.textContent = 'This browser does not support WebGL2.';
  throw new Error('WebGL2 not supported');
}

const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet
  .withApplicationArgumentsFromQuery()
  .create();

// Functions C# can call via [JSImport("...", "bagger/webgl")] and [JSImport("...", "bagger/ui")].
setModuleImports('bagger/webgl', webgl);
setModuleImports('bagger/ui', ui);

const exports = await getAssemblyExports(getConfig().mainAssemblyName);
const host = exports.Bagger.Web.GameHost;

await runMain();
host.Start();

// After a WebGL context loss + restore, C# re-uploads every mesh it owns.
webgl.setContextRestoredHandler(() => host.OnContextRestored());

// Clicks and taps on screen items → C#.
ui.setActivateHandler((screenId, itemId, option) => host.OnUiActivate(screenId, itemId, option));

// Keyboard → C#. Keys are identified by KeyboardEvent.code (keyboard-layout independent).
// While a screen is open C# does the navigation, so the browser must not also click the focused button
// (Enter/Space) or move the DOM focus (Tab, arrows).
const SCREEN_KEYS = new Set([
  'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Tab', 'Enter', 'NumpadEnter', 'Space', 'Escape',
]);
const onKey = (e, isDown) => {
  if (!e.code) {
    return; // e.g. IME composition or synthetic events without a physical key
  }
  const wasOpen = ui.isOpen();
  host.OnKey(e.code, isDown);
  if ((wasOpen || ui.isOpen()) && SCREEN_KEYS.has(e.code)) {
    e.preventDefault();
  }
};
window.addEventListener('keydown', (e) => onKey(e, true));
window.addEventListener('keyup', (e) => onKey(e, false));

// Losing focus or hiding the page releases held keys and pauses a running game.
window.addEventListener('blur', () => host.OnFocusLost());
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'hidden') {
    host.OnFocusLost();
  }
});

// Animation frames → C#. The C# loop converts timestamps into fixed simulation steps.
const frame = (timestamp) => {
  host.OnFrame(timestamp);
  requestAnimationFrame(frame);
};
requestAnimationFrame(frame);

// Read-only hook for automated browser tests and debugging (see tests/Bagger.E2E).
globalThis.bagger = Object.freeze({
  getState: () => JSON.parse(host.GetStateJson()),
});

status.textContent = '';
if (!ui.isOpen()) {
  canvas.focus();
}
document.body.dataset.ready = 'true';
