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

        // ReferenceScene.SkyColor = (0.53, 0.71, 0.88, 1.0)
        AssertColor([135, 181, 224, 255], pixels[0], tolerance: 2, "Sky");
    }
}
