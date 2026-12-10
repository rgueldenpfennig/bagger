---
name: wasm-interop
description: >
  How C# talks to the browser in bagger (standalone .NET WebAssembly, no Blazor) using [JSImport] and
  [JSExport]. USE FOR: adding a JS function callable from C#, exposing C# to JS, marshaling types
  (numbers, strings, arrays, spans, delegates, JSObject), per-frame interop performance, trimming/AOT
  concerns, the boot sequence in main.js, debugging interop errors.
  DO NOT USE FOR: Blazor IJSRuntime (not used here), WebGL specifics (see webgl-rendering).
---

# .NET WebAssembly ↔ JavaScript interop

## Boot sequence (`src/Bagger.Web/wwwroot/main.js`)

1. `webgl.attach(canvas)` creates the WebGL2 context (its result is passed to `GameHost.Start`);
   `audio.attach()` waits for the first user gesture, which creates and resumes the `AudioContext`
   (browsers allow that only inside a click, tap or key press).
2. `dotnet.create()` loads the runtime; `setModuleImports('bagger/webgl', webgl)`,
   `setModuleImports('bagger/ui', ui)`, `setModuleImports('bagger/storage', storage)` and
   `setModuleImports('bagger/audio', audio)` register the JS modules that C# `[JSImport]`s refer to by
   module name.
3. `getAssemblyExports(mainAssemblyName)` returns the `[JSExport]`s, e.g.
   `exports.Bagger.Web.GameHost.OnFrame(ts, pad)` (namespace path + class + method).
4. `runMain()` runs `Program.cs`, then `GameHost.Start(navigator.languages, webGl2Supported)` loads the
   settings (`localStorage` via `storage.js`, defaults from the languages) and opens the main menu
   (one `ui.setPage` and one `ui.render` call); without WebGL2 it only shows a translated status;
   `requestAnimationFrame` drives `OnFrame`, which also carries the gamepad's reading from
   `gamepad.js` (`poll()`: 4 axes + 17 button values, or `[]`; `takeIdChange()`: the pad's
   `Gamepad.id` only when it changed, else `null`) and the pointer events `touch.js` collected on the
   canvas since the last frame (5 numbers each, see `PointerInput.Decode`), so neither the pad nor
   touches cost an extra call. `OnViewport(width, height, devicePixelRatio, touchScreen,
   fullscreenSupported, fullscreen)` runs at start and on resize, rotation, pixel-ratio changes and
   `fullscreenchange` (`display.js` reads both full-screen flags, so leaving full screen with the
   browser's own gesture reaches C# too). Keys,
   focus loss, clicks on screen items and the mouse moving onto an item go to `OnKey`, `OnFocusLost`,
   `OnUiActivate` and `OnUiHover`. `GameHost` pushes the screen model to `ui.render` only
   when `UiPresenter` reports a change. audio.js reports state changes (unlocked, tab hidden or shown,
   failure) to `OnAudioStateChanged`, so C# reads the audio state without a call per frame.
5. `document.body.dataset.ready = 'true'` signals to tests that the game runs.

## Calling JS from C# ([JSImport])

1. Export the function from a module in `wwwroot/` (or add it to `webgl.js`).
2. Register a new module in `main.js` **before** `runMain()`: `setModuleImports('bagger/<name>', module)`.
3. Declare the binding in `src/Bagger.Web/Interop/`:

```csharp
[SupportedOSPlatform("browser")]
internal static partial class WebGlInterop
{
    [JSImport("clear", "bagger/webgl")]
    internal static partial void Clear(double r, double g, double b, double a);
}
```

## Calling C# from JS ([JSExport])

Add a `[JSExport]` static method to a `static partial class` (see `GameHost`). Keep it a one-line
forwarder into `Bagger.Core`: logic there is unit-testable, logic here is only E2E-testable.

## Marshaling cheat sheet

| C#                                        | JS                     | Notes                                       |
|-------------------------------------------|------------------------|---------------------------------------------|
| `int`, `double`, `float`, `bool`          | number / boolean       | cheapest                                    |
| `long`                                    | number                 | needs `[JSMarshalAs<JSType.Number>]`        |
| `string`                                  | string                 | copies; avoid per object per frame          |
| `byte[]`, `int[]`, `double[]`             | array (copy)           | `[JSMarshalAs<JSType.Array<...>>]`          |
| `Span<byte/int/double>`, `ArraySegment<T>`| `MemoryView` (no copy) | valid only during the call; JS must copy it (`view.slice()` / `view.copyTo(typedArray)`). No `Span<float>` and no `ReadOnlySpan<T>` |
| `JSObject`                                | any JS object          | dispose when done                           |
| `Action<...>`, `Func<...>`                | function               | `[JSMarshalAs<JSType.Function<...>>]`       |
| `Task` / `Task<T>`                        | Promise                | `[JSMarshalAs<JSType.Promise<...>>]`        |

### Float data (vertices, matrices)

`Span<float>` cannot be marshaled. Reinterpret the floats as their raw bits with
`MemoryMarshal.Cast<float, int>(span)` and pass a `Span<int>`; in JS copy the view into an
`Int32Array` that shares its `ArrayBuffer` with a `Float32Array` (`view.copyTo(bits)`, then read
`floats`). GL buffers only see bytes, so `gl.bufferData(target, view.slice(), usage)` works directly.
See `WebGlGraphicsDevice` and `webgl.js`.

## Performance rules (frame budget: 16.6 ms)

- Every interop call has fixed overhead. **Batch**: build a per-frame command/vertex/instance buffer
  in C# (a `Span<float>` over a pooled array) and pass it in **one** call; JS copies it into a
  typed array or GL buffer.
- **A per-frame call can return what JS measured** instead of adding a second call: `audio.js`'s
  `submit` starts the frame's voices (`AudioBatch`, float bits) and returns the output level as a
  `double` (see `WebAudioDevice`). State that changes rarely (e.g. the audio state) is pushed from JS
  to a `[JSExport]` when it changes, rather than polled every frame.
- Don't allocate per frame in hot paths (no LINQ, no closures; reuse buffers).
- Prefer numeric handles (int ids) for GPU resources over passing `JSObject`s every frame.
- Measure before optimizing (`performance.now()` in JS, `Stopwatch` in C#). Consider AOT
  (`<RunAOTCompilation>true</RunAOTCompilation>`, needs the `wasm-tools` workload) only with evidence.

## Trimming / AOT

- The app is published trimmed. Avoid reflection; use JSON source generators
  (`JsonSerializerContext`), as `EngineSnapshotJson` does.
- `[JSExport]` members are rooted automatically; anything reached only through reflection is not.
- The E2E tests run against the **published** output, so trimming bugs show up there.

## Gotchas

- WASM runs single-threaded here: never block (`.Result`, `.Wait()`); it deadlocks the page.
- `[JSImport]` modules must be registered before the first call.
- Exceptions thrown in C# surface as JS errors (`ManagedError`) and fail E2E tests via `PageErrors`.
- `AllowUnsafeBlocks` must stay enabled in `Bagger.Web.csproj` for the interop source generators.
