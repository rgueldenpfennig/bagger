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
out vec3 v_worldPosition;

void main() {
  // mat3(u_model) is a correct normal matrix for rotations, translations and uniform scales.
  v_normal = mat3(u_model) * a_normal;
  v_color = a_color;
  vec4 world = u_model * vec4(a_position, 1.0);
  v_worldPosition = world.xyz;
  gl_Position = u_viewProj * world;
}`;

const FRAGMENT_SHADER = `#version 300 es
precision highp float;

uniform vec3 u_lightDirection; // direction the light travels, normalized
uniform vec3 u_lightColor;
uniform vec3 u_skyColor;    // hemispheric ambient from above
uniform vec3 u_groundColor; // hemispheric ambient from below
uniform mat4 u_lightViewProj; // world → the shadow map's clip space
uniform vec3 u_shadow; // x: 1 if this frame has a shadow map, y: depth bias (depth-buffer units), z: normal offset (m)
uniform highp sampler2DShadow u_shadowMap;

in vec3 v_normal; // world space; interpolated, so renormalize (smooth side walls vary across a face)
in vec3 v_color; // linear RGB
in vec3 v_worldPosition;

out vec4 o_color;

// The fraction of the sun that reaches this fragment: 3 × 3 PCF taps, each a bilinear depth comparison.
float sunlight(vec3 normal, float facing) {
  if (u_shadow.x == 0.0) {
    return 1.0;
  }
  // Normal-offset bias: look up a point pushed off the surface, further the more the face grazes the light.
  vec3 position = v_worldPosition + normal * (u_shadow.z * (1.0 - facing));
  vec4 clip = u_lightViewProj * vec4(position, 1.0);
  vec3 coord = clip.xyz / clip.w * 0.5 + 0.5;
  if (coord.x < 0.0 || coord.x > 1.0 || coord.y < 0.0 || coord.y > 1.0) {
    return 1.0; // Outside the map: nothing casts a shadow there.
  }
  // The depth range covers only the casters. Receivers behind it (the ground) compare as if on the far plane, so
  // they stay shadowed where a caster is in front of them.
  float reference = min(coord.z, 1.0) - u_shadow.y;
  vec2 texel = 1.0 / vec2(textureSize(u_shadowMap, 0));
  float sum = 0.0;
  for (int y = -1; y <= 1; y++) {
    for (int x = -1; x <= 1; x++) {
      sum += texture(u_shadowMap, vec3(coord.xy + vec2(x, y) * texel, reference));
    }
  }
  return sum / 9.0;
}

// The highlight compression of the Khronos PBR Neutral tone map, without its toe (the 4 % Fresnel offset; nothing here
// adds specular light): colors up to 0.76 pass unchanged, brighter ones roll off toward 1. Matches ColorPipeline.ToneMap.
vec3 toneMap(vec3 color) {
  const float startCompression = 0.76;
  const float desaturation = 0.15;
  float peak = max(color.r, max(color.g, color.b));
  if (peak < startCompression) {
    return color;
  }
  const float d = 1.0 - startCompression;
  float newPeak = 1.0 - d * d / (peak + d - startCompression);
  color *= newPeak / peak;
  float g = 1.0 - 1.0 / (desaturation * (peak - newPeak) + 1.0);
  return mix(color, vec3(newPeak), g);
}

// The exact piecewise sRGB curve. Matches ColorSpace.LinearToSrgb in C#.
vec3 linearToSrgb(vec3 color) {
  vec3 c = clamp(color, 0.0, 1.0);
  return mix(1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, c * 12.92, lessThanEqual(c, vec3(0.0031308)));
}

// Lighting in linear RGB matches SceneLighting.Shade(normal, lit) in C#; the output matches ColorPipeline.ToDisplay.
void main() {
  vec3 normal = normalize(v_normal);
  vec3 ambient = mix(u_groundColor, u_skyColor, normal.y * 0.5 + 0.5);
  float facing = dot(normal, -u_lightDirection);
  float diffuse = max(facing, 0.0);
  // Faces turned away from the sun get no direct light anyway, so they need no lookup (and show no acne).
  float lit = diffuse > 0.0 ? sunlight(normal, facing) : 1.0;
  vec3 radiance = v_color * (ambient + u_lightColor * diffuse * lit);
  // The default framebuffer is not sRGB, so the shader tone-maps and encodes as its last step.
  o_color = vec4(linearToSrgb(toneMap(max(radiance, 0.0))), 1.0);
}`;

// Depth-only pass from the light: only the depth buffer of the shadow map is written.
const SHADOW_VERTEX_SHADER = `#version 300 es
layout(location = 0) in vec3 a_position;

uniform mat4 u_lightViewProj;
uniform mat4 u_model;

void main() {
  gl_Position = u_lightViewProj * u_model * vec4(a_position, 1.0);
}`;

const SHADOW_FRAGMENT_SHADER = `#version 300 es
precision mediump float;

void main() {
}`;

const FLOATS_PER_VERTEX = 9; // position, normal, color
const FLOATS_PER_INSTANCE = 16; // model matrix
const FRAME_FLOATS = 28; // view-projection, light direction, light color, sky, ground
const SHADOW_FLOATS = 19; // light view-projection, resolution, depth bias, normal offset
const DEFAULT_SHADOW_SIZE = 1024;

let gl = null;
let program = null;
let uniforms = null;
let shadowProgram = null;
let shadowUniforms = null;
/** The shadow map: { texture, framebuffer, size }. Lives in the GL context, so it is recreated after a loss. */
let shadowMap = null;
let shadowSize = DEFAULT_SHADOW_SIZE;
let contextRestoredHandler = null;
let pixelRatio = 1; // drawing-buffer pixels per CSS pixel; C# caps the device's ratio (Bagger.Core.Graphics.PixelRatio)

/** id (assigned by C#) → { vao, vertexBuffer, vertexBytes, indexBuffer, indexCount } */
const meshes = new Map();

const frameBits = new Int32Array(FRAME_FLOATS);
const frameFloats = new Float32Array(frameBits.buffer);
const shadowBits = new Int32Array(SHADOW_FLOATS);
const shadowFloats = new Float32Array(shadowBits.buffer);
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
    shadowProgram = null;
    shadowUniforms = null;
    shadowMap = null;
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
    lightViewProj: gl.getUniformLocation(program, 'u_lightViewProj'),
    shadow: gl.getUniformLocation(program, 'u_shadow'),
    shadowMap: gl.getUniformLocation(program, 'u_shadowMap'),
  };
  gl.useProgram(program);
  gl.uniform1i(uniforms.shadowMap, 0); // texture unit 0 always holds the shadow map
  shadowProgram = createProgram(SHADOW_VERTEX_SHADER, SHADOW_FRAGMENT_SHADER);
  shadowUniforms = {
    lightViewProj: gl.getUniformLocation(shadowProgram, 'u_lightViewProj'),
    model: gl.getUniformLocation(shadowProgram, 'u_model'),
  };
  createShadowMap(shadowSize);
  resize();
}

/**
 * (Re)creates the shadow map: a depth texture that is sampled with comparison and bilinear filtering (hardware PCF),
 * attached to a framebuffer without color. It always exists, even in frames without shadows, because the main
 * program's shadow sampler must always see a valid comparison texture.
 */
function createShadowMap(size) {
  if (shadowMap) {
    gl.deleteFramebuffer(shadowMap.framebuffer);
    gl.deleteTexture(shadowMap.texture);
  }
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, size, size);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
  const framebuffer = gl.createFramebuffer();
  gl.bindFramebuffer(gl.FRAMEBUFFER, framebuffer);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, texture, 0);
  gl.clearDepth(1);
  gl.clear(gl.DEPTH_BUFFER_BIT); // Nothing casts a shadow until the first shadow pass.
  const complete = gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;
  gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  gl.activeTexture(gl.TEXTURE0);
  gl.bindTexture(gl.TEXTURE_2D, texture);
  shadowMap = { texture, framebuffer, size, complete };
  shadowSize = size;
}

/** The shadow map's size and framebuffer status, for browser tests (e.g. after a context restore). */
export function shadowMapInfo() {
  return shadowMap && !gl.isContextLost() ? { size: shadowMap.size, complete: shadowMap.complete } : null;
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

/** Sets camera and lighting uniforms for the frame; it is unshadowed until drawShadowCasters runs. */
export function beginFrame(bits) {
  if (!ready()) {
    return;
  }
  bits.copyTo(frameBits);
  gl.useProgram(program);
  gl.uniform3f(uniforms.shadow, 0, 0, 0);
  gl.uniformMatrix4fv(uniforms.viewProj, false, frameFloats, 0, 16);
  gl.uniform3fv(uniforms.lightDirection, frameFloats, 16, 3);
  gl.uniform3fv(uniforms.lightColor, frameFloats, 19, 3);
  gl.uniform3fv(uniforms.skyColor, frameFloats, 22, 3);
  gl.uniform3fv(uniforms.groundColor, frameFloats, 25, 3);
}

/**
 * Renders the casters' depth into the shadow map from the light, then lets the frame's following draws sample it.
 * Front faces are culled, so the map holds the casters' back faces: lit faces never compare against themselves,
 * which keeps flat low-poly faces free of acne.
 */
export function drawShadowCasters(passBits, handles, bits) {
  if (!ready()) {
    return;
  }
  passBits.copyTo(shadowBits);
  const size = shadowFloats[16];
  if (!shadowMap || shadowMap.size !== size) {
    createShadowMap(size);
  }
  const count = copyInstances(handles, bits);

  gl.bindFramebuffer(gl.FRAMEBUFFER, shadowMap.framebuffer);
  gl.viewport(0, 0, size, size);
  gl.clear(gl.DEPTH_BUFFER_BIT);
  gl.cullFace(gl.FRONT);
  gl.useProgram(shadowProgram);
  gl.uniformMatrix4fv(shadowUniforms.lightViewProj, false, shadowFloats, 0, 16);
  drawCopiedInstances(shadowUniforms.model, count);
  gl.cullFace(gl.BACK);
  gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  gl.viewport(0, 0, gl.drawingBufferWidth, gl.drawingBufferHeight);

  gl.useProgram(program);
  gl.uniformMatrix4fv(uniforms.lightViewProj, false, shadowFloats, 0, 16);
  gl.uniform3f(uniforms.shadow, 1, shadowFloats[17], shadowFloats[18]);
}

/** Draws all instances of the frame: one draw call each, switching VAOs only when the mesh changes. */
export function drawInstances(handles, bits) {
  if (!ready()) {
    return;
  }
  const count = copyInstances(handles, bits);
  gl.useProgram(program);
  gl.activeTexture(gl.TEXTURE0);
  gl.bindTexture(gl.TEXTURE_2D, shadowMap.texture);
  drawCopiedInstances(uniforms.model, count);
}

/** Copies a batch into the reusable scratch arrays (growing them if needed) and returns its instance count. */
function copyInstances(handles, bits) {
  const count = handles.length;
  if (handleScratch.length < count) {
    handleScratch = new Int32Array(count * 2);
    matrixBits = new Int32Array(count * 2 * FLOATS_PER_INSTANCE);
    matrixFloats = new Float32Array(matrixBits.buffer);
  }
  handles.copyTo(handleScratch);
  bits.copyTo(matrixBits);
  return count;
}

/** Draws the copied instances with the current program, setting each model matrix at <modelLocation>. */
function drawCopiedInstances(modelLocation, count) {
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
    gl.uniformMatrix4fv(modelLocation, false, matrixFloats, i * FLOATS_PER_INSTANCE, FLOATS_PER_INSTANCE);
    gl.drawElements(gl.TRIANGLES, mesh.indexCount, gl.UNSIGNED_INT, 0);
  }
  gl.bindVertexArray(null);
}
