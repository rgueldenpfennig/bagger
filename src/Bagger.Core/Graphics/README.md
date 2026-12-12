# Graphics and rendering pipeline

How a frame of Bagger gets from the C# simulation onto the WebGL2 canvas. This README describes the
pipeline as it is implemented. For the rules to follow when you change it, see the
[`webgl-rendering` skill](../../../.claude/skills/webgl-rendering/SKILL.md). For the JS interop
mechanics, see the [`wasm-interop` skill](../../../.claude/skills/wasm-interop/SKILL.md).

## Layers

```mermaid
flowchart TD
    raf["requestAnimationFrame<br/>(wwwroot/main.js)"] --> host["GameHost.OnFrame<br/>(Bagger.Web)"]
    host --> shell["GameShell → GameLoop.OnFrame<br/>(Bagger.Core)"]
    shell -->|"0..n fixed 60 Hz steps"| world["World systems<br/>(input → machine → … → presentation)"]
    shell -->|"once per frame"| scene["GameScene.Render"]
    scene --> soil["SoilRenderer"]
    scene --> exc["ExcavatorRenderer"]
    soil --> batch["InstanceBatch"]
    exc --> batch
    scene -->|"IGraphicsDevice"| device["WebGlGraphicsDevice<br/>(Bagger.Web/Interop)"]
    device -->|"[JSImport] WebGlInterop"| js["wwwroot/webgl.js<br/>(raw WebGL2)"]
```

| Layer | Where | Responsibility |
|---|---|---|
| Scene | `GameScene`, `SoilRenderer`, `ExcavatorRenderer` (Bagger.Core) | Decides *what* to draw: camera, lighting, which meshes and where. |
| Abstraction | `IGraphicsDevice` (Bagger.Core) | Backend-neutral API: `Clear`, `CreateMesh`, `UpdateMesh`, `DeleteMesh`, `BeginFrame`, `DrawShadowCasters`, `DrawInstances`, `PixelRatio`. |
| Shadow math | `ShadowSettings`, `ShadowProjection`, `ShadowPass` (Bagger.Core) | Fits the sun's shadow map around the excavator, deterministically and snapped to texels. |
| Geometry | `MeshBuilder`, `Mesh`, `ExcavatorMeshes`, `HeightfieldMesher` (Bagger.Core) | Builds vertex data in C#. No model files and no textures. |
| Backend | `WebGlGraphicsDevice`, `WebGlInterop` (Bagger.Web) | Translates device calls into a few interop calls per frame. |
| GPU | `wwwroot/webgl.js` | Shaders, GL state, buffers and VAOs. It makes no rendering decisions. |
| Tests | `FakeGraphicsDevice` (Bagger.Core.Tests) | Records calls, so unit tests can assert on what a frame would draw. |

Everything above the backend line is plain C# without browser APIs, so it is unit-tested in
Bagger.Core.Tests.

## One frame

1. **Browser tick.** From `requestAnimationFrame`, `main.js` polls the gamepad once and calls
   `GameHost.OnFrame(timestamp, gamepad, idChange)`.
2. **Simulation.** `GameLoop.OnFrame` turns the elapsed time into zero or more fixed 60 Hz steps
   (`FixedTimestep`, at most 0.25 s of catch-up per frame) and runs `World.Update` for each step. The
   camera rig is a world system in the *presentation* phase, so the camera also moves at 60 Hz,
   deterministically. While a menu pauses the game, no steps run, but every frame is still rendered.
3. **Render.** `GameScene.Render(graphics, alpha)` runs once per display frame:
   1. `Clear(ClearColor)` fills the background with the sky: `GameScene.SkyColor` (sRGB (0.53, 0.71, 0.88))
      through the same tone map and sRGB encoding as lit surfaces (see [Color pipeline](#color-pipeline)).
   2. `BeginFrame(view, projection, lighting)` sets the camera matrices and lighting for the frame.
   3. `SoilRenderer.AddInstances` appends one entry per soil chunk to `_batch`, and
      `ExcavatorRenderer.AddInstances` one per excavator part to `_casters`: a mesh handle and a model
      matrix each. The excavator renderer also reports the parts' world-space bounds.
   4. `ShadowProjection.Fit` fits the shadow map around those bounds, and
      `DrawShadowCasters(pass, _casters)` renders the excavator's depth into it from the sun, in **one**
      interop call (see [Shadows](#shadows)). Skipped while `GameScene.Shadows.Enabled` is false.
   5. The casters are appended to `_batch`, and `_batch.SortByMesh()` orders the instances by mesh, so
      the backend switches vertex arrays rarely.
   6. `DrawInstances(_batch)` sends the whole batch to JS in **one** interop call.

   `alpha`, the fraction of a simulation step left over, is passed through but not used yet: nothing is
   interpolated between steps.
4. **After rendering.** `GameShell` submits the frame's sounds in one call (`SoundPlayer.EndFrame`).
   Then `GameHost` pushes changed HUD and screen models to `hud.js` and `ui.js`. These are DOM overlays,
   not part of the WebGL frame.

A frame therefore costs **three interop calls for 3D**, `beginFrame`, `drawShadowCasters` and
`drawInstances`, plus `clear`. The exceptions are frames that upload meshes: the first frame on a device, a respawn into a
new configuration, and soil edits.

## Coordinates and matrices

- **World space:** right-handed, **Y up**, 1 unit = 1 m, angles in radians. The excavator's forward
  direction at heading 0 is +X; the cab sits on the left side (−Z).
- **Matrices:** `System.Numerics` stores matrices row-major for row vectors (`v * M`). That memory
  layout is exactly the column-major layout GLSL expects for `M * v`, so matrices are uploaded as they
  are (`uniformMatrix4fv(…, false, …)`). C# composes `model * view * projection`; the shader computes
  `u_viewProj * u_model * vec4(position, 1)`.
- **View:** `Camera.ViewMatrix` = `Matrix4x4.CreateLookAt(Position, Target, Up)`. The camera looks
  down −Z in view space.
- **Projection:** `GlProjection.PerspectiveFieldOfView` maps depth to **[−1, 1]**, as WebGL clip space
  requires. `Matrix4x4.CreatePerspectiveFieldOfView` maps it to [0, 1] (Direct3D style) and must not
  be used. `Camera.AspectRatio` falls back to 1 for a collapsed canvas.
- **Normals:** the vertex shader uses `mat3(u_model)` as the normal matrix. That is only correct for
  rigid or uniformly scaled model matrices, so non-uniform sizes are baked into the meshes. The one
  exception is the soil in the bucket, scaled by (s, s, 1) with its fill level. That is safe because
  the fill is a flat prism extruded along Z: every face normal lies in the XY plane (scaled uniformly)
  or along Z (unchanged), and the fragment shader renormalizes. The other exception is a hose piece,
  scaled along its axis (local Y) only: it is an open tube whose smooth radial normals have no Y
  component, so the scale leaves them unit length and perpendicular to the piece
  (`ExcavatorRenderer.HosePiece`, tested in `HoseTests`).

## Meshes

### Vertex layout

`Mesh` is immutable: interleaved vertices plus 32-bit triangle indices.

| Floats | Offset | Attribute (shader location) |
|---|---|---|
| 3 | 0 (`PositionOffset`) | position, in the mesh's local frame (`a_position`, 0) |
| 3 | 3 (`NormalOffset`) | unit normal (`a_normal`, 1) |
| 3 | 6 (`ColorOffset`) | linear RGB color, 0..1 (`a_color`, 2); see [Color pipeline](#color-pipeline) |

`Mesh.FloatsPerVertex` = 9 (stride 36 bytes). Front faces wind **counter-clockwise** seen from
outside, and back faces are culled.

### MeshBuilder

`MeshBuilder` builds the procedural low-poly look from primitives: `AddTriangle`, `AddQuad`,
`AddPolygon` (a convex fan), `AddBox`, `AddChamferedBox`, `AddWedge`, `AddCylinder` (axis along Y),
`AddPrism` (a convex counter-clockwise profile extruded along Z) and `AddSweptTube`. Every primitive
faces outward, and all except an uncapped swept tube are closed.

- **Flat shading (default):** each face gets its own vertices and the face normal, giving crisp
  edges. Boxes and wedges are always flat. `AddCylinder` and `AddPrism` are flat unless they ask
  otherwise.
- **Smooth side walls (`SideShading.Smooth`):** for round parts. The side wall shares one vertex pair
  per profile corner. Its normal is the average of the two adjacent faces' normals, which is exactly
  radial for a regular polygon. The fragment shader interpolates the normals across a face, so the
  surface reads as curved. End caps stay flat. The triangle count is the same as flat (4n − 4 for n
  segments), with fewer vertices (4n instead of 6n).
- **Chamfered box (`AddChamferedBox`):** a box with all 12 edges beveled at 45°, so the edges catch
  the sun: 6 faces, 12 bevel strips and 8 corner triangles, each flat-shaded with its own normal (96
  vertices, 44 triangles). The chamfer must be less than half the smallest size.
- **Swept tube (`AddSweptTube`):** a round tube of constant radius along a piecewise-linear path
  (hydraulic hoses). Each straight piece is an exact cylinder, and the pieces meet in mitered joints.
  The cross-section is carried from piece to piece by parallel transport (the smallest rotation
  between the two directions), so the tube neither twists on straight runs nor flips at an inflection.
  The side wall is smooth, with one shared ring of vertices per path point. The ends are open unless
  `capped` is set, because hose ends sit inside fittings.

### What the scene is made of

| Mesh | Built by | Notes |
|---|---|---|
| Soil chunk | `HeightfieldMesher` | One grid vertex per height sample, shared by its triangles (smooth). Normals come from central differences, also across chunk borders, so no seams show. Colors depend on depth (`SoilColors`: grass, soil, deep). All chunks share one index array. |
| Undercarriage, house, boom, stick, tool | `ExcavatorMeshes.Build` | One mesh per component, in the component's local frame and inside its declared bounds. |
| Quick coupler | `ExcavatorMeshes.BuildCoupler` | Drawn with the tool's transform. |
| Cylinder barrel and rod | `ExcavatorMeshes.BuildBarrel` / `BuildRod` | One pair per cylinder spec, along +Y, placed pin to pin each frame (`ExcavatorRenderer.AlongY`). The barrel carries a steel fitting at each of its hose ports. |
| Hose piece | `ExcavatorMeshes.BuildHosePiece` | One open 8-sided tube from (0, 0, 0) to (0, 1, 0), shared by every piece of every hose (see [Hoses](#hoses)). |
| Soil in the bucket | `ExcavatorMeshes.BuildFill` | The bucket's side profile in soil color, built the first time a tool holds soil. Drawn only while it holds soil, scaled about `FillPivot` by the square root of the fill fraction. |

Round excavator parts (wheels, sprockets, idlers, rollers, pin bosses, the slewing ring) use
`ExcavatorMeshes.RoundSegments` = 24 segments. Cylinder barrels, rods and the exhaust use
`CylinderSegments` = 16. All of them have smooth side walls. Hoses, pipes and fittings use
`HoseSegments` = 8. The colors are in `ExcavatorPalette`, written in sRGB; the meshes carry their
linear values.

**Shape detail.** The house's blocks and the cab are chamfered boxes (`HouseChamfer` = 6 cm, thin
plates at most 40 % of their thickness), the counterweight has broad 15 cm bevels
(`CounterweightChamfer`), so the silhouette shows lit bevel edges. Hexagonal bolt heads lock the
boom's foot and stick pins and hold the counterweight. Steel pipes on the boom's back (feeding the
stick cylinder) and a valve block on the stick (feeding the tool cylinder) end in fittings, all inside
the components' meshes and bounds.

### Hoses

Each cylinder has two hydraulic hoses (cap end and rod end) from a port on the component that holds
its base pin to fittings near the barrel's base: the boom cylinders' from the house's front face, the
stick cylinder's from the boom's pipes, the tool cylinder's from the stick's valve block
(`HoseRouting.Layout`, derived from the components' parameters). The barrel swings about its base pin
as the joint moves, so a hose changes shape with the joint. Meshes are not rebuilt per frame, so a
hose is a chain of `HoseRouting.Pieces` = 3 straight pieces:

1. `HoseRouting.Route` computes 4 waypoints every frame from the current pins and ports: points of a
   cubic Bézier curve from the fixed port to the barrel port whose handles leave each port along its
   exit direction (`HandleShare` = 0.35 of their distance), the inner ones sagged by `Sag` = 4 cm
   toward the base component's −Y. Deterministic, without state, allocation-free.
2. `ExcavatorRenderer` draws each piece as one instance of the shared hose piece:
   `HosePiece(from, to)` is a rigid transform onto the segment times a scale along its axis only. At
   an inner waypoint both pieces reach `JointOverlap` = r · tan(bend / 2) past it, so no gap opens on
   the outside of the bend.

`HoseTests` sample every joint at its limits, default and in between (5 × 5 × 5 configurations): the
ends stay on their ports within 1 mm, each hose stays within `MinStretch`–`MaxStretch` (0.9–1.25) of
its rest length (at the default pose), no two pieces bend more than `MaxBend` = 120°, and the
waypoints stay inside the world bounds of the two components the cylinder connects plus
`ContainmentMargin` = 15 cm. The hoses belong to no component, so the bounds rule of the meshes does
not apply to them.

## Mesh lifetime and GPU resources

- **Handles:** `IGraphicsDevice.CreateMesh` returns an `int` handle. `MeshRegistry` assigns handles
  in C# (starting at 1, never reused) and keeps every mesh's CPU-side data. JS keeps a
  `Map<id, { vao, vertexBuffer, indexBuffer, … }>`.
- **Built once per device:** `ExcavatorRenderer` caches one handle per component, coupler and cylinder
  spec, and reuses them across frames and respawns. `SoilRenderer` uploads all chunks on the first
  frame on a device.
- **Soil edits:** the soil reports dirty chunks. `SoilRenderer` re-meshes at most
  `DefaultMaxChunksPerFrame` = 8 of them per frame (the oldest first; the rest wait) and calls
  `UpdateMesh`. Because the index list is unchanged, only the vertex buffer is re-uploaded, with
  `bufferSubData` when the size matches. `EngineSnapshot.ChunksRebuiltLastFrame` reports the count.
- **Level change:** `SoilRenderer.Release` deletes the old chunk meshes, and the new soil is uploaded
  on the next frame.
- **Context loss:** `webgl.js` calls `preventDefault()` on `webglcontextlost` and forgets every GL
  object. On `webglcontextrestored`, it rebuilds the programs, the shadow map and GL state, then calls
  `GameHost.OnContextRestored`, which re-uploads every mesh from `MeshRegistry` under the same handles.
  Game code notices nothing.

## Camera

`ExcavatorCamera` produces the `Camera` for the active view. `C` toggles between the two views.

| View | Placement | FOV | Near / far |
|---|---|---|---|
| Chase (default) | 10.5 m behind, 4 m to the cab side and 6 m above a focus 1.2 m over the slewing ring. It aims 30 % of the way from that focus to the tool tip and eases toward its target with a 0.25 s time constant, once per simulation step. | 55° | 0.1 m / 200 m |
| Cab | At the operator's eye in the house frame, looking ahead and slightly down. | 70° | 0.05 m / 200 m |

The chase state keeps following while the cab view is active, so switching back is smooth.

## Lighting and shading

`SceneLighting` holds one directional light plus **hemispheric ambient** light. The fragment shader
computes, in linear RGB, the same factor as `SceneLighting.Shade(n, lit)`, with `n` the renormalized world-space normal
and `lit` the fraction of the sun the shadow map lets through (0 in full shadow, 1 in full sun):

```
ambient = mix(groundColor, skyColor, n.y / 2 + 0.5)    // up: sky, down: ground, horizontal: midpoint
diffuse = max(dot(n, −lightDirection), 0)
color   = vertexColor × (ambient + lightColor × diffuse × lit)    // linear, may exceed 1
output  = ColorPipeline.ToDisplay(color)                          // tone map, then sRGB
```

Shadows dim only the sun's part: a shaded surface keeps its ambient light. `GameScene.Lighting` is
settable from Core (for a later day and night cycle); it stays a plain input, so the sun's direction and
the shadow are deterministic.

| Parameter (`GameScene.Lighting`) | Value |
|---|---|
| Light direction (travels toward) | normalize(−0.5, −1, 0.4): the sun is high, in front of the machine (+X) and on its cab side (−Z) |
| Light color | 0.85 |
| Sky color (ambient from above) | (0.17, 0.18, 0.21), slightly cool |
| Ground color (ambient from below) | (0.06, 0.05, 0.035), darker and warm |

The intensities are linear. They were retuned with linear lighting (#65) so the default chase view keeps
its overall brightness: the canvas's mean luma at spawn was 127.8 before and is 130.5 after
(`RenderingTests` keeps it within ±10 %). There are no textures, fog or specular highlights.

## Color pipeline

Colors and light behave like light: lighting is computed in **linear RGB**, then tone-mapped and written
as **sRGB**.

1. **Colors are written in sRGB.** `ExcavatorPalette` and `SoilColors` hold `SrgbColor`s, values picked
   by eye on a display. `SrgbColor.Linear` converts them once, when the color is created, with the exact
   piecewise curve (`ColorSpace.SrgbToLinear`: c / 12.92 up to the knee at 0.04045, ((c + 0.055) /
   1.055)^2.4 above). Meshes carry the linear values; soil colors are blended in linear RGB.
2. **Lighting is linear** (see above) and may exceed 1.
3. **Output stage**, the last step of the fragment shader, mirrored by `ColorPipeline.ToDisplay`:
   - **Tone map** (`ColorPipeline.ToneMap`): the highlight compression of the
     [Khronos PBR Neutral](https://github.com/KhronosGroup/ToneMapping/tree/main/PBR_Neutral) operator.
     Colors whose brightest channel stays below 0.76 pass unchanged, so the palette keeps its hue and
     saturation; brighter ones roll off smoothly toward 1 (C1-continuous, never reaching it) and are
     desaturated toward white, so highlights do not clip. The operator's toe, which subtracts up to
     0.04 for the 4 % Fresnel reflection of physically based materials, is left out: nothing here adds
     that reflection, and the toe would crush tracks, tires and pins to black.
   - **sRGB encoding** with the exact curve (`ColorSpace.LinearToSrgb`).

Everything happens in the forward fragment shader: the WebGL2 default framebuffer cannot be sRGB, and
float render targets (`EXT_color_buffer_float`) are not available on every phone, so there is no
offscreen HDR pass and no post-processing. The clear color goes through `ToDisplay` in C#
(`GameScene.ClearColor`), so the sky matches lit surfaces. The HUD and the screens are HTML, outside the
canvas, and are not affected.

**Predicting a pixel:** `ColorPipeline.ToDisplay(color.Linear × lighting.Shade(normal, lit))`, as
`PixelPrediction` does in the browser tests.

## Shadows

The excavator casts a sun shadow onto the soil and onto itself (the house shades the tracks, the boom
the house). It is one **shadow map**: a depth texture rendered from the sun every frame.

| `ShadowSettings` (`GameScene.Shadows`) | Default | Meaning |
|---|---|---|
| `Enabled` | true | Off: no shadow pass, frames are drawn unshadowed (as `default(ShadowSettings)`). |
| `Resolution` | 1024 | Edge length of the square map in texels (64–4096). |
| `DepthBias` | 0.01 m | Constant bias along the light, converted to depth-buffer units over the pass's depth range. |
| `NormalOffset` | 1.5 texels | The receiver is looked up this far along its normal, scaled by 1 − n·l (more on grazing faces). |

**Fitting (Core, `ShadowProjection.Fit`).** The light view is a pure rotation from the world origin
along the light direction (`LightView`). The world bounds of the excavator's parts (each mesh's box,
placed by its model matrix) are transformed into it. The square around them gets a margin of 0.25 m,
its edge is rounded up to whole 0.5 m steps (twice, which leaves slack for the snapping), and its corner
is snapped to whole texels. While the machine drives, the map therefore moves by whole texels and keeps
its texel size, so the shadow's edges do not shimmer; the size changes only when the machine's extent
crosses a step (turning, stretching the arm). The default map covers about 10–14 m (about 1 cm per
texel), not the 64 m of soil. The orthographic depth range (`GlProjection.Orthographic`, depth mapped to
[−1, 1]) covers only the casters plus the margin. `ShadowPass` carries the matrices and the biases in
shader units; `ShadowPass.ToShadowMap` maps a world point into the map for tests.

**Depth pass (`webgl.js`, `drawShadowCasters`).** A depth-only program draws every caster into a
`DEPTH_COMPONENT24` texture attached to a framebuffer without color. **Front faces are culled**, so
the map holds the casters' back faces: a lit face never compares against itself, which keeps the flat
low-poly faces free of acne without a large bias. Only the excavator casts; the soil does not yet.

**Lookup (fragment shader, `sunlight()`).** The world position, pushed along the normal by the normal
offset, is projected into the map. Outside the map the fragment is lit. Depths beyond the far plane
(the ground under the machine) are clamped to it, so they stay shadowed where a caster is in front of
them. The constant bias is subtracted, and **3 × 3 PCF** taps of a `sampler2DShadow` with `LINEAR`
filtering (each tap a bilinear 2 × 2 comparison) give soft edges. Faces turned away from the sun skip
the lookup: they get no direct light anyway.

**Without a shadow pass** (`beginFrame` resets it), the frame is drawn unshadowed. The shadow texture
always exists, even then, because a `sampler2DShadow` must always see a valid comparison texture.

## WebGL2 backend

- **Context:** `canvas.getContext('webgl2', { antialias: true, depth: true })`. Depth test is on,
  back faces are culled, and front faces are counter-clockwise. Without WebGL2, the game shows a
  translated message instead of starting.
- **Shaders:** GLSL ES 3.00, two programs. The main vertex shader transforms the position and the
  normal and passes the world position on; the fragment shader does the lighting and the shadow lookup
  above, then tone-maps and encodes to sRGB. The depth program only transforms positions with the light's view-projection. A compile or
  link failure throws with the driver's info log.
- **Frame data:** `BeginFrame` packs 28 floats into one interop call: view-projection (16), light
  direction (3), light color (3), sky (3) and ground (3). `DrawShadowCasters` packs 19: the light's
  view-projection (16), resolution, depth bias and normal offset, plus the casters' handles and
  matrices.
- **Draw data:** `DrawInstances` sends the mesh handles and 16 floats per model matrix. JS
  interop cannot marshal `Span<float>`, so floats travel as their raw IEEE-754 bits in
  `Span<int>`. `webgl.js` copies them into reusable `Int32Array`s that share their buffers with
  `Float32Array`s, so nothing is converted or allocated per frame.
- **Per instance:** one `uniformMatrix4fv` and one `drawElements` call, in both passes. The VAO is bound only when the
  mesh changes, which is why the batch is sorted by mesh.
- **Resizing:** a `ResizeObserver` keeps the drawing buffer at CSS size × `IGraphicsDevice.PixelRatio`
  and updates the viewport. `GameShell.OnViewportChanged` sets that ratio to the device's
  `devicePixelRatio` capped at 2 (`PixelRatio.Effective`, snapshot field `pixelRatio`), so phones do not
  render 9× the CSS pixels. The scene reads `IGraphicsDevice.Width/Height` every frame for the aspect
  ratio.
- **Full screen:** the `Viewport` report also says whether the browser supports full screen and whether
  the page is in it (also on `fullscreenchange`); `Viewport.OffersFullscreen` (supported, and not a
  touch screen held upright) puts a *Full screen* / *Exit full screen* button on the main menu and the pause screen.
  The button calls `IDisplay` (`RequestFullscreen`/`ExitFullscreen`; `display.js` in the browser,
  `FixedDisplay` by default), which makes the whole document full screen; the resize that follows goes
  through the ordinary viewport handling.

## Frame budget

| | Draw calls | Triangles |
|---|---|---|
| Soil (flat, 64 m × 64 m: 256 × 256 cells of 0.25 m in 8 × 8 chunks of 32 × 32 cells) | 64 | 131,072 (2,048 per chunk) |
| Excavator, tracked with bucket: 5 components + coupler + 4 cylinders × (barrel + rod) + 8 hoses × 3 pieces | 38 | 4,024 |
| Excavator, wheeled with bucket | 38 | 3,624 |
| Soil in the bucket, only while it holds soil | +1 | + one flat prism |
| Shadow pass: the excavator again (tracked, empty bucket) | 38 | 4,024 |
| **Frame (tracked, empty bucket)** | **140** | **139,120** |

The shape detail (#26) adds **24 draw calls per pass**, one per hose piece, and 1,252 triangles to
the excavator: 256 for chamfers, 120 for bolt heads, 168 for the boom's pipes and fittings, 100 for
the stick's valve block and fittings, 224 for the barrels' fittings and 384 for the hose pieces.

The shadow pass draws every caster again, so draw calls must stay at most **twice those without
shadows plus 4** (102 → at most 208). Since only the excavator casts, it adds 38.

`IGraphicsDevice.LastFrameStats` (`RenderStats`) reports the draw calls and triangles of the last
frame. `MeshRegistry.Measure` computes them and validates every handle before anything reaches JS.
`EngineSnapshot.DrawCalls` and `Triangles` expose them to browser tests. `F3` shows the frame rate. The
unit tests `GameSceneTests.Render_RoundPartsAddABoundedNumberOfTrianglesAndNoDrawCalls`,
`GameSceneTests.Render_ShapeDetailAddsOnlyTheHosePiecesAsDrawCalls` (without shadows) and
`ShadowSceneTests.Render_DrawCallsAtMostDoubleThoseWithoutShadowsPlusASmallConstant` pin the numbers
above; `ShadowTests` checks the bound in the browser and `ShapeDetailTests` the detail's draw calls
and, loosely, its triangles (at most 2,000 per pass).

## Testing

- **Unit tests** (`tests/Bagger.Core.Tests`): `FakeGraphicsDevice` records `Clear`, `BeginFrame`,
  created meshes and draws. Tests assert the call order, sorted batches, draw calls and triangles.
  `MeshAssert` checks unit normals, outward winding (flat or smooth) and closed surfaces for every
  primitive. `SceneLighting`, `GlProjection` and `ShadowProjection`, `ColorSpace` and `ColorPipeline` are tested as plain math; the fake
  records shadow passes (`ShadowPasses`), so tests assert the pass structure.
- **Browser tests** (`tests/Bagger.E2E/RenderingTests`): these drive the published app in headless
  Chromium. They read pixels inside the next animation frame and compare them with colors predicted in Core
  (`PixelPrediction`: `Shade` + `ColorPipeline.ToDisplay`, ±2 per channel): faces facing up, partly
  sunlit and turned away from the sun, and the soil after `updateMesh` (a red above the tone map's
  shoulder). The chase view's mean luma at spawn must stay within ±10 % of its value before linear lighting. They also cover context loss and restore (including the shadow map),
  shader error messages, and `updateMesh`. Probe flat faces of known orientation: Chromium renders in
  software, edges are anti-aliased, and with 8-bit output a smooth surface can't be told from a faceted
  one near a highlight or on near-black materials.
- **Shadow tests** (`tests/Bagger.E2E/ShadowTests`): `ShadowReference` rebuilds the excavator and the
  camera of an `EngineSnapshot` (`Excavator`, `Camera`) in Core and ray-casts the excavator's
  triangles toward the sun and toward the camera. Ground pixels clearly inside the shadow (all
  neighbors 12 cm around shadowed too, and visible) must show the soil with ambient light only, those
  clearly outside the sunlit soil, at spawn and after a slew. Artifact checks: the luminance of lit
  9 × 9 patches on the ground and on the engine hood stays flat (acne), and the ground strip right behind
  the track, where only the track shades it, is dark from the first pixel (peter-panning; a 10 cm bias
  already fails it). Headless Chromium computes both passes' depths identically, so acne only shows
  there when front-face culling and the biases are removed; the hood patch catches that.

## Extending the pipeline

To add a rendering capability (for example a new uniform or textures):

1. extend `IGraphicsDevice` in Core;
2. implement it in `WebGlGraphicsDevice` and `webgl.js`, keeping the number of interop calls per frame
   constant (batch data into spans);
3. update `FakeGraphicsDevice`;
4. unit-test the game-side use;
5. add an E2E test for the visible effect;
6. update this README and the `webgl-rendering` skill.

Keep `SceneLighting.Shade`, `ColorPipeline` and the fragment shader in step: tests compute expected pixel
colors from `Shade` and `ColorPipeline.ToDisplay`.
