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
- **Math:** `System.Numerics` only (`Vector3`, `Matrix4x4`, `Quaternion`). Use
  `Matrix4x4.CreatePerspectiveFieldOfView` and `CreateLookAt` (right-handed by default).
- **Matrix upload:** System.Numerics stores row-major matrices for row vectors (`v * M`). That memory
  layout equals the column-major layout GLSL expects for `M * v`, so upload the 16 floats as-is with
  `uniformMatrix4fv(loc, false, data)` and write `gl_Position = u_viewProj * u_model * vec4(pos, 1.0)`.
  Compose in C# as `model * view * projection`.
- **Projection depth range pitfall:** `Matrix4x4.CreatePerspectiveFieldOfView` maps depth to
  [0, 1] (Direct3D style), but WebGL clip space expects [−1, 1] and has no `clipControl`. Use a
  GL-style projection helper in Core (z mapped to [−1, 1]) and unit-test that near/far map to −1/+1.
- **Resources:** create GPU objects once and refer to them by `int` handles returned from JS
  (`createMesh(...) → id`); JS keeps a `Map<int, WebGLObject>`. Provide explicit delete calls.
- **Shaders:** GLSL ES 3.00 (`#version 300 es`). Compile/link failures must throw with the info log
  so tests fail loudly.
- **Per-frame data:** batch into one buffer per frame (see wasm-interop); avoid one call per object.
- **Resizing/DPI:** `webgl.js` keeps the drawing buffer at CSS size × `devicePixelRatio` and updates
  the viewport. Read `IGraphicsDevice.Width/Height` each frame for the aspect ratio.
- **Context loss:** once GPU resources exist, handle `webglcontextlost`/`webglcontextrestored`
  (recreate the resources from C#).

## Testing rendering

- **Unit:** assert on the calls `FakeGraphicsDevice` recorded (camera matrices, draw order, ...).
- **E2E:** read pixels inside the next animation frame, after the game has rendered it (see
  `StartupTests.Canvas_UsesWebGl2AndIsClearedEveryFrame`). Compare with a tolerance (±2 per channel).
  Headless Chromium renders in software (SwiftShader), so probe flat-colored areas rather than
  anti-aliased edges.
- Expose rendering stats (draw calls, triangle count) through `EngineSnapshot` when useful.
