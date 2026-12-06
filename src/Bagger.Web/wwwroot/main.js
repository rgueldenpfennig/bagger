// Boots the .NET WebAssembly runtime and wires the browser (WebGL canvas, keyboard, animation frames)
// to the C# game loop. Keep this file thin: game logic belongs in C# (Bagger.Core).
import { dotnet } from './_framework/dotnet.js';
import * as webgl from './webgl.js';

const status = document.getElementById('status');
const canvas = document.getElementById('game-canvas');

if (!webgl.attach(canvas)) {
  status.textContent = 'This browser does not support WebGL2.';
  throw new Error('WebGL2 not supported');
}

const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet
  .withApplicationArgumentsFromQuery()
  .create();

// Functions C# can call via [JSImport("...", "bagger/webgl")].
setModuleImports('bagger/webgl', webgl);

const exports = await getAssemblyExports(getConfig().mainAssemblyName);
const host = exports.Bagger.Web.GameHost;

await runMain();
host.Start();

// After a WebGL context loss + restore, C# re-uploads every mesh it owns.
webgl.setContextRestoredHandler(() => host.OnContextRestored());

// Keyboard → C#. Keys are identified by KeyboardEvent.code (keyboard-layout independent).
window.addEventListener('keydown', (e) => host.OnKey(e.code, true));
window.addEventListener('keyup', (e) => host.OnKey(e.code, false));
window.addEventListener('blur', () => host.OnBlur());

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
canvas.focus();
document.body.dataset.ready = 'true';
