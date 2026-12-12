---
name: webgl-rendering
description: >
  Conventions for 3D rendering in bagger with WebGL2 behind the IGraphicsDevice abstraction.
  USE FOR: adding rendering features (meshes, shaders, cameras, lights, textures), extending
  IGraphicsDevice and its WebGL implementation, matrix/coordinate conventions with System.Numerics,
  resizing/DPI, testing rendering in unit and browser tests.
  DO NOT USE FOR: general JS interop mechanics (see wasm-interop).
---

# 3D rendering (WebGL2)

The pipeline as built (frame flow, meshes, camera, lighting, backend, frame budget) is described in
[`src/Bagger.Core/Graphics/README.md`](../../../src/Bagger.Core/Graphics/README.md). Keep it up to
date when you change rendering.

## Layers

```
IGame.Render(IGraphicsDevice, alpha)   Bagger.Core   decides WHAT to draw
IGraphicsDevice                        Bagger.Core   backend-neutral API (grow it as needed)
WebGlGraphicsDevice → WebGlInterop     Bagger.Web    translates to interop calls
wwwroot/webgl.js                       JS            raw WebGL2 calls, resource tables
FakeGraphicsDevice                     Core.Tests    records calls for assertions
```

To add a capability: extend `IGraphicsDevice` → implement it in `WebGlGraphicsDevice` and `webgl.js`
→ update `FakeGraphicsDevice` → unit-test the game-side usage → E2E-test the visible effect.

## Conventions

- **Coordinates:** right-handed, **Y up**, camera looks down −Z, 1 unit = 1 m, angles in radians,
  counter-clockwise front faces, back-face culling on.
- **Math:** `System.Numerics` only (`Vector3`, `Matrix4x4`, `Quaternion`). Use `Matrix4x4.CreateLookAt`
  (right-handed by default) via `Camera`, and `GlProjection.PerspectiveFieldOfView` for projections.
- **Matrix upload:** System.Numerics stores row-major matrices for row vectors (`v * M`). That memory
  layout equals the column-major layout GLSL expects for `M * v`, so upload the 16 floats as-is with
  `uniformMatrix4fv(loc, false, data)` and write `gl_Position = u_viewProj * u_model * vec4(pos, 1.0)`.
  Compose in C# as `model * view * projection`.
- **Projection depth range pitfall:** `Matrix4x4.CreatePerspectiveFieldOfView` maps depth to
  [0, 1] (Direct3D style), but WebGL clip space expects [−1, 1] and has no `clipControl`. Never use
  it; use `GlProjection` (z mapped to [−1, 1], unit-tested).
- **Meshes:** build them in C# with `MeshBuilder` (box, cylinder, wedge, prism, quad, polygon):
  interleaved position/normal/color (`Mesh.FloatsPerVertex` = 9), per-face normals (flat shading) by
  default, CCW from outside, closed. Round parts pass `SideShading.Smooth` to `AddCylinder`/`AddPrism`:
  the side wall shares one vertex pair per profile corner whose normal averages the two adjacent faces
  (radial for a regular polygon), end caps stay flat, and the triangle count stays the same. Upload once with `IGraphicsDevice.CreateMesh` → `int` handle. Handles are
  assigned in C# by `MeshRegistry`, which also keeps the CPU-side data; JS keeps a
  `Map<id, {vao, buffers}>`. Delete with `DeleteMesh`. Meshes that change (soil chunks) keep their
  handle: `UpdateMesh` replaces the data, and re-uploads only the vertex buffer when the index list is
  unchanged (`bufferSubData` when the size matches). `SoilRenderer` rebuilds only dirty chunks, at most
  N per frame (`EngineSnapshot.ChunksRebuiltLastFrame`). Model matrices must be rigid or uniformly
  scaled (the shader uses `mat3(u_model)` as normal matrix); bake non-uniform sizes into the mesh.
  Exception: a scale along one local axis is safe for a mesh whose normals have no component along
  that axis (the open hose piece, stretched along Y by `ExcavatorRenderer.HosePiece`); test the
  transformed normals as `HoseTests` does. Parts that move with joints (hoses) are chains of such
  pieces placed per frame, never rebuilt meshes.
- **Shaders:** GLSL ES 3.00 (`#version 300 es`). Compile/link failures must throw with the info log
  so tests fail loudly.
- **Frame:** `Clear` → `BeginFrame(view, projection, SceneLighting)` → `DrawShadowCasters(ShadowPass,
  InstanceBatch)` (optional) → `DrawInstances(InstanceBatch)`.
  The batch holds parallel arrays (mesh handles + 16 floats per model matrix) and reaches JS in one
  interop call; call `SortByMesh()` first so JS switches VAOs rarely. Reuse the batch every frame.
- **Lighting:** one directional light + hemispheric ambient (sky color from above, darker ground color
  from below, blended by the world-space normal's Y: `mix(ground, sky, n.y / 2 + 0.5)`), Lambert
  diffuse with vertex colors. The fragment shader renormalizes the interpolated normal (smooth side
  walls vary across a face). `SceneLighting.Shade(normal)` gives the factor the shader applies; keep it
  and `webgl.js` in step. Shadows dim only the directional part: `Shade(normal, lit)` with `lit` in [0, 1].
- **Color pipeline:** light is computed in **linear RGB**. Colors are written in sRGB (`SrgbColor`, as
  in `ExcavatorPalette` and `SoilColors`) and meshes carry their `.Linear` value (converted once with
  `ColorSpace.SrgbToLinear`, never in the shader). The fragment shader's last step is
  `ColorPipeline.ToDisplay`: a tone map (PBR Neutral's highlight compression, identity below 0.76),
  then the exact sRGB curve. Anything cleared or drawn outside the shader goes through `ToDisplay` in
  C# first (`GameScene.ClearColor`). A pixel is predicted as
  `ToDisplay(color.Linear * Shade(normal, lit))`; keep `ColorPipeline` and `webgl.js` in step. The
  HUD and screens are DOM and are not affected.
- **Shadows:** one sun shadow map (see "Shadows" in the Graphics README). Core fits it
  (`ShadowProjection.Fit`: rotation-only light view, size in 0.5 m steps, corner snapped to texels, so
  it neither shimmers nor wastes resolution) around the excavator's bounds (`ExcavatorRenderer.Bounds`);
  settings (`ShadowSettings`: resolution, depth bias, normal offset) and the sun (`SceneLighting`) are
  plain inputs on `GameScene`. `webgl.js` draws the casters with front faces culled into a
  `DEPTH_COMPONENT24` texture and samples it with 3 × 3 PCF of a `sampler2DShadow`. Only the excavator
  casts; the soil and the excavator receive. The shadow pass may at most double the draw calls (+ 4).
  A new caster goes into the `_casters` batch of `GameScene.Render`; a new receiver needs nothing.
- **8-bit pixel checks have limits:** near a Lambert maximum, or on near-black materials (tires are
  0.05), neighboring pixels round to the same value whether the surface is smooth or faceted. Pin
  normals and lighting math in unit tests; in E2E tests probe flat faces of known orientation.
- **Resizing/DPI:** `webgl.js` keeps the drawing buffer at CSS size × `IGraphicsDevice.PixelRatio` and
  updates the viewport. `GameShell.OnViewportChanged` sets that ratio to the device's
  `devicePixelRatio` capped at 2 (`PixelRatio.Effective`, snapshot field `pixelRatio`), so phones do not
  render 9× the CSS pixels. Read `IGraphicsDevice.Width/Height` each frame for the aspect ratio.
- **Context loss:** `webgl.js` calls `preventDefault()` on `webglcontextlost`, rebuilds its state
  (programs, shadow map, GL flags) on `webglcontextrestored`, then calls `GameHost.OnContextRestored`, which
  re-uploads every mesh from `MeshRegistry` under the same handles. Game code notices nothing.

## Testing rendering

- **Unit:** assert on the calls `FakeGraphicsDevice` recorded (camera matrices, draw order, ...).
- **E2E:** read pixels inside the next animation frame, after the game has rendered it (see
  `StartupTests.Canvas_UsesWebGl2AndIsClearedToSkyColorEveryFrame`). Compare with a tolerance (±2 per
  channel) against the Core prediction (`PixelPrediction.Lit`: `Shade` + `ColorPipeline.ToDisplay`).
  Headless Chromium renders in software (SwiftShader), so probe flat-colored areas rather than
  anti-aliased edges.
- `EngineSnapshot.DrawCalls` / `Triangles` report the last rendered frame (`IGraphicsDevice.LastFrameStats`).
- **Shadows in E2E:** `ShadowReference` rebuilds the excavator and camera from `EngineSnapshot`
  (`Excavator`, `Camera`) and ray-casts the expected shadow; compare only pixels clearly inside or
  outside it (`ClassifyGround`), with soil colors from `PixelPrediction` (`Shade(normal, lit)` + `ToDisplay`).
