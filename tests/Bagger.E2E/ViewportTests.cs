namespace Bagger.E2E;

[TestClass]
public sealed class ViewportTests : BrowserTest
{
    [TestMethod]
    public async Task DrawingBuffer_MatchesViewport()
    {
        await OpenGameAsync();

        await WaitForStateAsync(s => s.Width == Viewport.Width && s.Height == Viewport.Height);
    }

    [TestMethod]
    public async Task DrawingBuffer_FollowsWindowResize()
    {
        await OpenGameAsync();

        await Page.SetViewportSizeAsync(640, 480);

        await WaitForStateAsync(s => s.Width == 640 && s.Height == 480);
    }
}
