namespace Bagger.E2E;

[TestClass]
public sealed class RenderingTests : BrowserTest
{
    // Expected colors = vertex color × (ambient + light · max(0, n · −lightDirection)), see
    // ReferenceScene: ambient 0.35, light 0.65, light direction normalize(−0.5, −1, −0.3).
    // The camera looks at the cube's center from front-right, so the screen center shows its +Z face
    // (n · −l = 0.259 → factor 0.518). The ground faces up (n · −l = 0.864 → factor 0.912).
    private static readonly int[] CubeFrontFace = [126, 73, 13, 255];   // (0.95, 0.55, 0.10) × 0.518
    private static readonly int[] GroundLight = [128, 109, 77, 255];    // (0.55, 0.47, 0.33) × 0.912
    private static readonly int[] GroundDark = [116, 98, 67, 255];      // (0.50, 0.42, 0.29) × 0.912

    private const int Tolerance = 3;

    [TestMethod]
    public async Task Scene_ShowsCubeAtCenterAndGroundAtBottom()
    {
        await OpenGameAsync();

        var pixels = await ReadPixelsAsync((0.5, 0.5), (0.5, 0.95));

        AssertColor(CubeFrontFace, pixels[0], Tolerance, "Cube (screen center)");
        AssertGround(pixels[1]);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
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
        AssertColor(CubeFrontFace, (await ReadPixelsAsync((0.5, 0.5)))[0], Tolerance, "Cube before context loss");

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

        var pixels = await ReadPixelsAsync((0.5, 0.5), (0.5, 0.95));

        AssertColor(CubeFrontFace, pixels[0], Tolerance, "Cube after context restore");
        AssertGround(pixels[1]);
        var state = await GetStateAsync();
        Assert.IsGreaterThanOrEqualTo(2, state.DrawCalls);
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

    // The probe may land on either checker color (or the blend at a cell border).
    private static void AssertGround(int[] actual)
    {
        for (var i = 0; i < 4; i++)
        {
            var low = Math.Min(GroundLight[i], GroundDark[i]) - Tolerance;
            var high = Math.Max(GroundLight[i], GroundDark[i]) + Tolerance;
            Assert.IsTrue(
                actual[i] >= low && actual[i] <= high,
                $"Ground (bottom of screen): channel {i} = {actual[i]} not in [{low}, {high}]; pixel [{string.Join(", ", actual)}].");
        }
    }
}
