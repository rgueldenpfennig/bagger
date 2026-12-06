namespace Bagger.E2E;

[TestClass]
public sealed class StartupTests : BrowserTest
{
    [TestMethod]
    public async Task App_BootsWithoutErrors()
    {
        await OpenGameAsync();

        Assert.AreEqual("Bagger", await Page.TitleAsync());
        Assert.IsTrue(await Page.GetByTestId("game-canvas").IsVisibleAsync());
        Assert.IsFalse(await Page.GetByTestId("status").IsVisibleAsync(), "Status text should be hidden once ready.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task GameLoop_AdvancesSimulationAndFrames()
    {
        await OpenGameAsync();
        var first = await GetStateAsync();

        var later = await WaitForStateAsync(s => s.Tick >= first.Tick + 30 && s.Frame > first.Frame);

        Assert.IsGreaterThan(first.Tick, later.Tick);
    }

    [TestMethod]
    public async Task Canvas_UsesWebGl2AndIsClearedEveryFrame()
    {
        await OpenGameAsync();

        // Runs inside the next animation frame, after the game has rendered it.
        var pixel = await Page.EvaluateAsync<int[]>("""
            () => new Promise(resolve => requestAnimationFrame(() => {
              const gl = document.querySelector('[data-testid=game-canvas]').getContext('webgl2');
              const px = new Uint8Array(4);
              gl.readPixels(gl.drawingBufferWidth >> 1, gl.drawingBufferHeight >> 1, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, px);
              resolve(Array.from(px));
            }))
            """);

        // PlaceholderGame.ClearColor = (0.11, 0.17, 0.33, 1.0)
        int[] expected = [28, 43, 84, 255];
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.IsLessThanOrEqualTo(2, Math.Abs(expected[i] - pixel[i]), $"Channel {i}: expected ~{expected[i]}, got {pixel[i]}.");
        }
    }
}
