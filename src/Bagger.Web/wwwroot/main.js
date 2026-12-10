// Boots the .NET WebAssembly runtime and wires the browser (WebGL canvas, UI overlay, HUD, audio, keyboard,
// gamepad, touch, viewport and full screen, focus, animation frames) to the C# game shell. Keep this file thin: game logic belongs in C# (Bagger.Core).
import { dotnet } from './_framework/dotnet.js';
import * as webgl from './webgl.js';
import * as ui from './ui.js';
import * as hud from './hud.js';
import * as storage from './storage.js';
import * as audio from './audio.js';
import * as gamepad from './gamepad.js';
import * as touch from './touch.js';
import * as display from './display.js';

// All player-facing text comes translated from C#; only "Loading…" in index.html is shown before .NET runs.
const canvas = document.getElementById('game-canvas');
ui.attach({
  overlay: document.getElementById('ui-overlay'),
  canvas,
  status: document.getElementById('status'),
  frameRate: document.getElementById('frame-rate'),
  garage: document.getElementById('garage-button'),
});
hud.attach({
  hud: document.getElementById('hud'),
  help: document.getElementById('help-panel'),
});
touch.attach({ layer: document.getElementById('touch-controls'), canvas });
const webGl2Supported = webgl.attach(canvas);
// Audio starts with the first user gesture (click, tap or key press); without Web Audio the game is silent.
audio.attach();

const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet
  .withApplicationArgumentsFromQuery()
  .create();

// Functions C# can call via [JSImport("...", "bagger/<module>")].
setModuleImports('bagger/webgl', webgl);
setModuleImports('bagger/ui', ui);
setModuleImports('bagger/hud', hud);
setModuleImports('bagger/storage', storage);
setModuleImports('bagger/audio', audio);
setModuleImports('bagger/touch', touch);
setModuleImports('bagger/display', display);

const exports = await getAssemblyExports(getConfig().mainAssemblyName);
const host = exports.Bagger.Web.GameHost;

await runMain();

// The browser's preferred languages pick the default language and unit system (saved choices win).
const browserLanguages = navigator.languages?.length ? [...navigator.languages] : [navigator.language ?? ''];
if (!host.Start(browserLanguages, webGl2Supported)) {
  throw new Error('WebGL2 not supported'); // C# has shown a translated message in the status line.
}

// After a WebGL context loss + restore, C# re-uploads every mesh it owns.
webgl.setContextRestoredHandler(() => host.OnContextRestored());

// Audio state changes (unlocked, tab hidden or shown, failure) → C#.
audio.setStateHandler((state) => host.OnAudioStateChanged(state));

// Clicks and taps on screen items and the garage button, and the mouse moving onto items → C#.
ui.setActivateHandler((screenId, itemId, option) => host.OnUiActivate(screenId, itemId, option));
ui.setHoverHandler((screenId, itemId) => host.OnUiHover(screenId, itemId));
ui.setGarageHandler(() => host.OnGarageButton());

// Keyboard → C#. Keys are identified by KeyboardEvent.code (keyboard-layout independent).
// When C# consumes a key (screen navigation, pause, F3), the browser must not act on it as well, e.g.
// click the focused button (Enter/Space), move the DOM focus (Tab) or open find-next (F3).
const onKey = (e, isDown) => {
  if (!e.code) {
    return; // e.g. IME composition or synthetic events without a physical key
  }
  if (host.OnKey(e.code, isDown)) {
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

// The window's size, pixel ratio, primary pointer and full screen → C#: at start, on resize and rotation, when the pixel
// ratio changes (browser zoom, another monitor) and when the page enters or leaves full screen (also with the browser's
// own gesture or Escape). C# lays out the touch controls, caps the pixel ratio, asks to turn a phone held upright and
// offers or relabels the full-screen button.
const coarsePointer = matchMedia('(pointer: coarse)');
const reportViewport = () =>
  host.OnViewport(
    window.innerWidth,
    window.innerHeight,
    window.devicePixelRatio || 1,
    coarsePointer.matches,
    display.isSupported(),
    display.isFullscreen());
const watchPixelRatio = () => {
  matchMedia(`(resolution: ${window.devicePixelRatio || 1}dppx)`).addEventListener('change', () => {
    reportViewport();
    watchPixelRatio();
  }, { once: true });
};
window.addEventListener('resize', reportViewport);
coarsePointer.addEventListener('change', reportViewport);
display.setChangeHandler(reportViewport);
watchPixelRatio();
reportViewport();

// Animation frames → C#, each with the gamepad's reading (polled here, not in a timer) and the pointer events since
// the last frame. The C# loop converts timestamps into fixed simulation steps.
const frame = (timestamp) => {
  host.OnFrame(timestamp, gamepad.poll(), gamepad.takeIdChange(), touch.pointerEvents());
  touch.clearPointerEvents();
  requestAnimationFrame(frame);
};
requestAnimationFrame(frame);

// Read-only hook for automated browser tests and debugging (see tests/Bagger.E2E).
globalThis.bagger = Object.freeze({
  getState: () => JSON.parse(host.GetStateJson()),
});

ui.setStatus('');
if (!ui.isOpen()) {
  canvas.focus();
}
document.body.dataset.ready = 'true';
