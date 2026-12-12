using System.Numerics;
using Bagger.Core;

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
    public async Task Canvas_UsesWebGl2AndIsClearedToSkyColorEveryFrame()
    {
        await OpenGameAsync();

        // The top edge of the view is above the horizon, so only the clear color is visible there.
        var pixels = await ReadPixelsAsync((0.5, 0.02));

        // The sky's radiance through the same tone map and sRGB encoding as lit surfaces (GameScene.ClearColor).
        var clear = GameScene.ClearColor;
        AssertColor(PixelPrediction.Bytes(new Vector3(clear.X, clear.Y, clear.Z)), pixels[0], tolerance: 2, "Sky");
    }
}
