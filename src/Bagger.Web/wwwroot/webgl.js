// WebGL2 primitives imported by C# (Bagger.Web.Interop.WebGlInterop). Keep it low-level:
// rendering decisions belong in C#.
let gl = null;

/** Creates the WebGL2 context. Returns false if the browser does not support WebGL2. */
export function attach(canvas) {
  gl = canvas.getContext('webgl2', { antialias: true, depth: true });
  if (!gl) {
    return false;
  }
  gl.enable(gl.DEPTH_TEST);
  resize();
  new ResizeObserver(resize).observe(canvas);
  return true;
}

/** Matches the drawing buffer to the canvas' displayed size (in device pixels). */
function resize() {
  const canvas = gl.canvas;
  const dpr = window.devicePixelRatio || 1;
  const width = Math.max(1, Math.round(canvas.clientWidth * dpr));
  const height = Math.max(1, Math.round(canvas.clientHeight * dpr));
  if (canvas.width !== width || canvas.height !== height) {
    canvas.width = width;
    canvas.height = height;
  }
  gl.viewport(0, 0, gl.drawingBufferWidth, gl.drawingBufferHeight);
}

export const width = () => gl.drawingBufferWidth;
export const height = () => gl.drawingBufferHeight;

export function clear(r, g, b, a) {
  gl.clearColor(r, g, b, a);
  gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
}
