// WebGL2 primitives imported by C# (Bagger.Web.Interop.WebGlInterop). Keep it low-level:
// rendering decisions belong in C#.
//
// Float data arrives from C# as raw IEEE-754 bits in Int32 MemoryViews (interop cannot marshal
// Span<float>). Each scratch Int32Array below shares its ArrayBuffer with a Float32Array, so copying
// the bits in once makes them readable as floats without conversion or per-frame allocation.

const VERTEX_SHADER = `#version 300 es
layout(location = 0) in vec3 a_position;
layout(location = 1) in vec3 a_normal;
layout(location = 2) in vec3 a_color;

uniform mat4 u_viewProj;
uniform mat4 u_model;

out vec3 v_normal;
out vec3 v_color;

void main() {
  // mat3(u_model) is a correct normal matrix for rotations, translations and uniform scales.
  v_normal = mat3(u_model) * a_normal;
  v_color = a_color;
  gl_Position = u_viewProj * u_model * vec4(a_position, 1.0);
}`;

const FRAGMENT_SHADER = `#version 300 es
precision highp float;

uniform vec3 u_lightDirection; // direction the light travels, normalized
uniform vec3 u_lightColor;
uniform vec3 u_skyColor;    // hemispheric ambient from above
uniform vec3 u_groundColor; // hemispheric ambient from below

in vec3 v_normal; // world space; interpolated, so renormalize (smooth side walls vary across a face)
in vec3 v_color;

out vec4 o_color;

// Matches SceneLighting.Shade in C#.
void main() {
  vec3 normal = normalize(v_normal);
  vec3 ambient = mix(u_groundColor, u_skyColor, normal.y * 0.5 + 0.5);
  float diffuse = max(dot(normal, -u_lightDirection), 0.0);
  o_color = vec4(v_color * (ambient + u_lightColor * diffuse), 1.0);
}`;

const FLOATS_PER_VERTEX = 9; // position, normal, color
const FLOATS_PER_INSTANCE = 16; // model matrix
const FRAME_FLOATS = 28; // view-projection, light direction, light color, sky, ground

let gl = null;
let program = null;
let uniforms = null;
let contextRestoredHandler = null;
let pixelRatio = 1; // drawing-buffer pixels per CSS pixel; C# caps the device's ratio (Bagger.Core.Graphics.PixelRatio)

/** id (assigned by C#) → { vao, vertexBuffer, vertexBytes, indexBuffer, indexCount } */
const meshes = new Map();

const frameBits = new Int32Array(FRAME_FLOATS);
const frameFloats = new Float32Array(frameBits.buffer);
let handleScratch = new Int32Array(64);
let matrixBits = new Int32Array(64 * FLOATS_PER_INSTANCE);
let matrixFloats = new Float32Array(matrixBits.buffer);

/** Creates the WebGL2 context. Returns false if the browser does not support WebGL2. */
export function attach(canvas) {
  gl = canvas.getContext('webgl2', { antialias: true, depth: true });
  if (!gl) {
    return false;
  }

  canvas.addEventListener('webglcontextlost', (e) => {
    // preventDefault tells the browser we can handle a restore. Every GL object is gone now.
    e.preventDefault();
    meshes.clear();
    program = null;
    uniforms = null;
  });
  canvas.addEventListener('webglcontextrestored', () => {
    initState();
    contextRestoredHandler?.();
  });

  initState();
  new ResizeObserver(resize).observe(canvas);
  return true;
}

/** Registers the callback that recreates C#-owned resources after a context restore. */
export function setContextRestoredHandler(handler) {
  contextRestoredHandler = handler;
}

/** (Re)creates everything that lives in the GL context, except meshes (owned by C#). */
function initState() {
  gl.enable(gl.DEPTH_TEST);
  gl.enable(gl.CULL_FACE);
  gl.cullFace(gl.BACK);
  gl.frontFace(gl.CCW);
  program = createProgram(VERTEX_SHADER, FRAGMENT_SHADER);
  uniforms = {
    viewProj: gl.getUniformLocation(program, 'u_viewProj'),
    model: gl.getUniformLocation(program, 'u_model'),
    lightDirection: gl.getUniformLocation(program, 'u_lightDirection'),
    lightColor: gl.getUniformLocation(program, 'u_lightColor'),
    skyColor: gl.getUniformLocation(program, 'u_skyColor'),
    groundColor: gl.getUniformLocation(program, 'u_groundColor'),
  };
  resize();
}

function compileShader(type, source) {
  const shader = gl.createShader(type);
  gl.shaderSource(shader, source);
  gl.compileShader(shader);
  if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) {
    const log = gl.getShaderInfoLog(shader);
    gl.deleteShader(shader);
    const kind = type === gl.VERTEX_SHADER ? 'vertex' : 'fragment';
    throw new Error(`Failed to compile ${kind} shader: ${log}`);
  }
  return shader;
}

/**
 * Compiles and links a program on the current context. Throws with the driver's info log on failure.
 * Exported (not only used internally) so browser tests can check the error path with broken sources.
 */
export function createProgram(vertexSource, fragmentSource) {
  const vertex = compileShader(gl.VERTEX_SHADER, vertexSource);
  const fragment = compileShader(gl.FRAGMENT_SHADER, fragmentSource);
  const result = gl.createProgram();
  gl.attachShader(result, vertex);
  gl.attachShader(result, fragment);
  gl.linkProgram(result);
  gl.deleteShader(vertex);
  gl.deleteShader(fragment);
  if (!gl.getProgramParameter(result, gl.LINK_STATUS)) {
    const log = gl.getProgramInfoLog(result);
    gl.deleteProgram(result);
    throw new Error(`Failed to link shader program: ${log}`);
  }
  return result;
}

/** Sets the drawing-buffer pixels per CSS pixel (decided by C#) and resizes the buffer at once. */
export function setPixelRatio(ratio) {
  pixelRatio = ratio;
  resize();
}

/** Matches the drawing buffer to the canvas' displayed size times the pixel ratio. */
function resize() {
  const canvas = gl.canvas;
  const width = Math.max(1, Math.round(canvas.clientWidth * pixelRatio));
  const height = Math.max(1, Math.round(canvas.clientHeight * pixelRatio));
  if (canvas.width !== width || canvas.height !== height) {
    canvas.width = width;
    canvas.height = height;
  }
  gl.viewport(0, 0, gl.drawingBufferWidth, gl.drawingBufferHeight);
}

const ready = () => program !== null && !gl.isContextLost();

export const width = () => gl.drawingBufferWidth;
export const height = () => gl.drawingBufferHeight;

export function clear(r, g, b, a) {
  gl.clearColor(r, g, b, a);
  gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
}

/** Uploads a mesh under the C#-assigned id (replacing an existing one with that id). */
export function createMesh(id, vertexBits, indices) {
  if (gl.isContextLost()) {
    return; // C# re-uploads every mesh once the context is restored.
  }
  deleteMesh(id);

  const vao = gl.createVertexArray();
  gl.bindVertexArray(vao);

  // The bytes of the Int32 copy are the vertex floats; GL only sees bytes.
  const vertexBuffer = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, vertexBuffer);
  gl.bufferData(gl.ARRAY_BUFFER, vertexBits.slice(), gl.STATIC_DRAW);
  const stride = FLOATS_PER_VERTEX * 4;
  for (const [location, offset] of [[0, 0], [1, 12], [2, 24]]) {
    gl.enableVertexAttribArray(location);
    gl.vertexAttribPointer(location, 3, gl.FLOAT, false, stride, offset);
  }

  const indexBuffer = gl.createBuffer();
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, indexBuffer);
  gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, indices.slice(), gl.STATIC_DRAW);

  gl.bindVertexArray(null);
  meshes.set(id, { vao, vertexBuffer, vertexBytes: vertexBits.byteLength, indexBuffer, indexCount: indices.length });
}

/** Replaces the vertex data of an uploaded mesh; its indices stay. Same size: updated in place. */
export function updateMesh(id, vertexBits) {
  if (gl.isContextLost()) {
    return; // C# re-uploads every mesh once the context is restored.
  }
  const mesh = meshes.get(id);
  if (!mesh) {
    throw new Error(`Unknown mesh id ${id}.`);
  }
  gl.bindBuffer(gl.ARRAY_BUFFER, mesh.vertexBuffer);
  if (vertexBits.byteLength === mesh.vertexBytes) {
    gl.bufferSubData(gl.ARRAY_BUFFER, 0, vertexBits.slice());
  } else {
    gl.bufferData(gl.ARRAY_BUFFER, vertexBits.slice(), gl.DYNAMIC_DRAW);
    mesh.vertexBytes = vertexBits.byteLength;
  }
  gl.bindBuffer(gl.ARRAY_BUFFER, null);
}

export function deleteMesh(id) {
  const mesh = meshes.get(id);
  if (!mesh) {
    return;
  }
  gl.deleteVertexArray(mesh.vao);
  gl.deleteBuffer(mesh.vertexBuffer);
  gl.deleteBuffer(mesh.indexBuffer);
  meshes.delete(id);
}

/** Sets camera and lighting uniforms for the frame. */
export function beginFrame(bits) {
  if (!ready()) {
    return;
  }
  bits.copyTo(frameBits);
  gl.useProgram(program);
  gl.uniformMatrix4fv(uniforms.viewProj, false, frameFloats, 0, 16);
  gl.uniform3fv(uniforms.lightDirection, frameFloats, 16, 3);
  gl.uniform3fv(uniforms.lightColor, frameFloats, 19, 3);
  gl.uniform3fv(uniforms.skyColor, frameFloats, 22, 3);
  gl.uniform3fv(uniforms.groundColor, frameFloats, 25, 3);
}

/** Draws all instances of the frame: one draw call each, switching VAOs only when the mesh changes. */
export function drawInstances(handles, bits) {
  if (!ready()) {
    return;
  }
  const count = handles.length;
  if (handleScratch.length < count) {
    handleScratch = new Int32Array(count * 2);
    matrixBits = new Int32Array(count * 2 * FLOATS_PER_INSTANCE);
    matrixFloats = new Float32Array(matrixBits.buffer);
  }
  handles.copyTo(handleScratch);
  bits.copyTo(matrixBits);

  gl.useProgram(program);
  let currentId = -1;
  let mesh = null;
  for (let i = 0; i < count; i++) {
    const id = handleScratch[i];
    if (id !== currentId) {
      mesh = meshes.get(id);
      if (!mesh) {
        throw new Error(`Unknown mesh id ${id}.`);
      }
      gl.bindVertexArray(mesh.vao);
      currentId = id;
    }
    gl.uniformMatrix4fv(uniforms.model, false, matrixFloats, i * FLOATS_PER_INSTANCE, FLOATS_PER_INSTANCE);
    gl.drawElements(gl.TRIANGLES, mesh.indexCount, gl.UNSIGNED_INT, 0);
  }
  gl.bindVertexArray(null);
}
