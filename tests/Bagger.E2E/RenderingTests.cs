namespace Bagger.E2E;

[TestClass]
public sealed class RenderingTests : BrowserTest
{
    // Expected colors = vertex color × (ambient + light · max(0, n · −lightDirection)), see
    // GameScene: ambient 0.35, light 0.65, light direction normalize(−0.5, −1, 0.4).
    // The camera looks at the excavator from the front left. BodyProbe is where the house's left side (the
    // engine hood behind the cab, a −Z face at about (−1.2, 1.75, −1.25)) appears on a 1280 × 720 canvas:
    // n · −l = 0.337 → factor 0.569. The ground faces up (n · −l = 0.842 → factor 0.897).
    private static readonly (double X, double Y) BodyProbe = (0.6295, 0.4857);
    private static readonly int[] BodySide = [138, 104, 15, 255];       // (0.95, 0.72, 0.10) × 0.569
    private static readonly int[] GroundLight = [126, 108, 76, 255];    // (0.55, 0.47, 0.33) × 0.897
    private static readonly int[] GroundDark = [114, 96, 67, 255];      // (0.50, 0.42, 0.29) × 0.897

    private const int Tolerance = 3;

    [TestMethod]
    public async Task Scene_ShowsExcavatorBodyAndGroundAtBottom()
    {
        await OpenGameAsync();

        var pixels = await ReadPixelsAsync(BodyProbe, (0.5, 0.95));

        AssertColor(BodySide, pixels[0], Tolerance, "Excavator body (house side)");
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
        AssertColor(BodySide, (await ReadPixelsAsync(BodyProbe))[0], Tolerance, "Body before context loss");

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

        AssertColor(BodySide, pixels[0], Tolerance, "Body after context restore");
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
