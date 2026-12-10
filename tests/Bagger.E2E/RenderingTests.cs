using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.E2E;

[TestClass]
public sealed class RenderingTests : BrowserTest
{
    // Expected colors are predicted in Core the way the fragment shader computes them (PixelPrediction): the palette
    // color in linear RGB × SceneLighting.Shade, then ColorPipeline.ToDisplay (tone map and sRGB encoding).
    // The chase camera looks at the excavator from behind and above. BodyProbe is where the top of the engine hood
    // (an upward face at about (−1.2, 2.2, −0.6), behind the cab) appears on a 1280 × 720 canvas. Upward faces get
    // the sky as ambient and n · −l = 0.842 of the sun, the flat soil too (its smooth normals point straight up there).
    private static readonly (double X, double Y) BodyProbe = (0.5101, 0.5644);
    private static readonly int[] BodyTop = PixelPrediction.Lit(ExcavatorPalette.Body, Vector3.UnitY);
    private static readonly int[] Grass = PixelPrediction.Lit(SoilColors.Grass, Vector3.UnitY);

    // The house's side on the cab side (normal −Z, n · −l = 0.337: partly sunlit) and the counterweight's rear face
    // (normal −X, turned away from the sun: ambient light only), at spawn in the chase view.
    private static readonly (double X, double Y) SideProbe = (0.48, 0.60);
    private static readonly (double X, double Y) RearProbe = (0.56, 0.68);

    // The chase view at spawn, before lighting became linear (#65): the mean luma (Rec. 709 weights on the sRGB bytes)
    // of the 1280 × 720 canvas, measured on main at 78da002.
    private const double MeanLumaBeforeLinearLighting = 127.8;

    private const int Tolerance = 2;

    [TestMethod]
    public async Task Scene_ShowsExcavatorBodyAndGroundAtBottom()
    {
        await OpenGameAsync();

        var pixels = await ReadPixelsAsync(BodyProbe, (0.5, 0.95));

        AssertColor(BodyTop, pixels[0], Tolerance, "Excavator body (engine hood)");
        AssertGround(pixels[1]);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task LitFaces_MatchTheCorePrediction()
    {
        await OpenGameAsync();

        var pixels = await ReadPixelsAsync(BodyProbe, SideProbe, RearProbe);

        AssertColor(BodyTop, pixels[0], Tolerance, "Engine hood, facing up");
        AssertColor(PixelPrediction.Lit(ExcavatorPalette.Body, -Vector3.UnitZ), pixels[1], Tolerance, "House side, facing −Z (partly sunlit)");
        AssertColor(PixelPrediction.Lit(ExcavatorPalette.Body, -Vector3.UnitX), pixels[2], Tolerance, "Counterweight rear, facing −X (ambient only)");
    }

    [TestMethod]
    public async Task Frame_MeanLuminanceStaysWithinTenPercentOfBeforeLinearLighting()
    {
        await OpenGameAsync();
        await WaitForStateAsync(s => s.Tick >= 60);

        var mean = await Page.EvaluateAsync<double>("""
            () => new Promise(resolve => requestAnimationFrame(() => {
              const gl = document.querySelector('[data-testid=game-canvas]').getContext('webgl2');
              const w = gl.drawingBufferWidth, h = gl.drawingBufferHeight;
              const px = new Uint8Array(w * h * 4);
              gl.readPixels(0, 0, w, h, gl.RGBA, gl.UNSIGNED_BYTE, px);
              let sum = 0;
              for (let i = 0; i < px.length; i += 4) {
                sum += 0.2126 * px[i] + 0.7152 * px[i + 1] + 0.0722 * px[i + 2];
              }
              resolve(sum / (w * h));
            }))
            """);

        Assert.AreEqual(MeanLumaBeforeLinearLighting, mean, MeanLumaBeforeLinearLighting * 0.1, "Mean luma of the chase view at spawn.");
    }

    [TestMethod]
    public async Task State_ReportsDrawCallsAndTriangles()
    {
        await OpenGameAsync();

        var state = await WaitForStateAsync(s => s.Frame > 0);

        Assert.IsGreaterThanOrEqualTo(2, state.DrawCalls);
        Assert.IsGreaterThan(0, state.Triangles);
    }

    [TestMethod]
    public async Task ContextLossAndRestore_RecreatesMeshesAndKeepsRendering()
    {
        await OpenGameAsync();
        AssertColor(BodyTop, (await ReadPixelsAsync(BodyProbe))[0], Tolerance, "Body before context loss");

        var wasLost = await Page.EvaluateAsync<bool>("""
            async () => {
              const canvas = document.querySelector('[data-testid=game-canvas]');
              const gl = canvas.getContext('webgl2');
              const ext = gl.getExtension('WEBGL_lose_context');
              const event = (name) => new Promise((resolve, reject) => {
                canvas.addEventListener(name, resolve, { once: true });
                setTimeout(() => reject(new Error(`${name} did not fire`)), 10000);
              });
              const lost = event('webglcontextlost');
              ext.loseContext();
              await lost;
              const wasLost = gl.isContextLost();
              // Restoring is only allowed once the 'lost' event has finished dispatching (and the app
              // called preventDefault); our await resumes during dispatch, so yield one task first.
              await new Promise(resolve => setTimeout(resolve, 0));
              const restored = event('webglcontextrestored');
              ext.restoreContext();
              await restored;
              return wasLost;
            }
            """);
        Assert.IsTrue(wasLost, "The context should have been lost.");
        var afterRestore = await GetStateAsync();
        await WaitForStateAsync(s => s.Frame > afterRestore.Frame + 2);

        var pixels = await ReadPixelsAsync(BodyProbe, (0.5, 0.95));

        AssertColor(BodyTop, pixels[0], Tolerance, "Body after context restore");
        AssertGround(pixels[1]);
        var state = await GetStateAsync();
        Assert.IsGreaterThanOrEqualTo(2, state.DrawCalls);

        // The shadow map (a depth texture and its framebuffer) was recreated, and the shadow is back on the ground.
        var shadowMap = await Page.EvaluateAsync<int[]?>("""
            async () => {
              const webgl = await import(new URL('webgl.js', document.baseURI).href);
              const info = webgl.shadowMapInfo();
              return info ? [info.size, info.complete ? 1 : 0] : null;
            }
            """);
        CollectionAssert.AreEqual(new[] { 1024, 1 }, shadowMap, "Shadow map size and framebuffer completeness.");
        var reference = ShadowReference.From(state);
        var shadowed = ShadowReference.Spread(reference.ClassifyGround(halfSize: 8, spacing: 0.5f, radius: 0.12f).Shadowed, 10);
        Assert.IsNotEmpty(shadowed);
        var shade = await ReadPixelsAsync([.. shadowed.Select(reference.ToScreen)]);
        for (var i = 0; i < shade.Length; i++)
        {
            AssertColor(reference.ShadowedGrass, shade[i], Tolerance, $"Ground at {shadowed[i]} in the shadow after the restore");
        }

        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task ShaderCompileError_ThrowsWithInfoLog()
    {
        await OpenGameAsync();

        var message = await CreateProgramAsync(
            "void main() { gl_Position = vec4(0.0); }",
            "precision highp float; out vec4 o_color; void main() { o_color = undeclaredColor; }");

        Assert.StartsWith("Failed to compile fragment shader:", message);
        Assert.Contains("undeclaredColor", message, "The driver's info log should be part of the message.");
    }

    [TestMethod]
    public async Task ShaderLinkError_ThrowsWithInfoLog()
    {
        await OpenGameAsync();

        // Each shader compiles on its own, but the fragment input has no matching vertex output.
        var message = await CreateProgramAsync(
            "void main() { gl_Position = vec4(0.0); }",
            "precision highp float; in vec3 v_missing; out vec4 o_color; void main() { o_color = vec4(v_missing, 1.0); }");

        Assert.StartsWith("Failed to link shader program:", message);
        Assert.IsGreaterThan("Failed to link shader program: ".Length, message.Trim().Length, "The driver's info log should be part of the message.");
    }

    [TestMethod]
    public async Task UpdateMesh_ReplacesTheVertexDataOfTheSoilChunks()
    {
        await OpenGameAsync();
        AssertGround((await ReadPixelsAsync((0.5, 0.95)))[0]);

        // The soil's 64 chunk meshes are created first (handles 1–64, chunk order by Z then X). Re-upload each with
        // the same flat grid in red, through the same webgl.js module instance the game uses.
        var error = await Page.EvaluateAsync<string>("""
            async () => {
              const webgl = await import(new URL('webgl.js', document.baseURI).href);
              const n = 33, spacing = 0.25;
              for (let k = 0; k < 64; k++) {
                const cx = k % 8, cz = Math.floor(k / 8);
                const floats = new Float32Array(n * n * 9);
                for (let row = 0, o = 0; row < n; row++) {
                  for (let column = 0; column < n; column++, o += 9) {
                    const x = -32 + (cx * 32 + column) * spacing, z = -32 + (cz * 32 + row) * spacing;
                    floats.set([x, 0, z, 0, 1, 0, 1, 0, 0], o);
                  }
                }
                const bits = new Int32Array(floats.buffer);
                webgl.updateMesh(k + 1, { byteLength: bits.byteLength, slice: () => bits });
              }
              try {
                webgl.updateMesh(99999, { byteLength: 0, slice: () => new Int32Array(0) });
                return 'no error';
              } catch (e) {
                return e.message;
              }
            }
            """);

        Assert.AreEqual("Unknown mesh id 99999.", error);
        // Linear red under the sun's full light lies above the tone map's shoulder, so it is compressed and desaturated.
        var red = PixelPrediction.Bytes(ColorPipeline.ToDisplay(Vector3.UnitX * PixelPrediction.Lighting.Shade(Vector3.UnitY)));
        AssertColor(red, (await ReadPixelsAsync((0.5, 0.95)))[0], Tolerance, "Red soil after the update");
        Assert.AreEqual(0, (await GetStateAsync()).ChunksRebuiltLastFrame, "C# did not rebuild anything.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    // Calls webgl.js createProgram (the same module instance the game uses) and returns the error message.
    private async Task<string> CreateProgramAsync(string vertexBody, string fragmentBody) =>
        await Page.EvaluateAsync<string>("""
            async ([vertex, fragment]) => {
              const webgl = await import(new URL('webgl.js', document.baseURI).href);
              try {
                webgl.createProgram(`#version 300 es\n${vertex}`, `#version 300 es\n${fragment}`);
                return 'no error';
              } catch (e) {
                return e.message;
              }
            }
            """, new[] { vertexBody, fragmentBody });

    // The untouched soil surface is grass-colored.
    private static void AssertGround(int[] actual) => AssertColor(Grass, actual, Tolerance, "Soil (bottom of screen)");
}
