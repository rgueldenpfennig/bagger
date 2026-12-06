namespace Bagger.E2E;

[TestClass]
public sealed class InputTests : BrowserTest
{
    [TestMethod]
    public async Task KeyboardEvents_ReachTheEngine()
    {
        await OpenGameAsync();

        await Page.Keyboard.DownAsync("KeyW");
        await Page.Keyboard.DownAsync("ArrowLeft");
        await WaitForStateAsync(s => s.HeldKeys.SequenceEqual(["ArrowLeft", "KeyW"]));

        await Page.Keyboard.UpAsync("KeyW");
        await WaitForStateAsync(s => s.HeldKeys.SequenceEqual(["ArrowLeft"]));
    }

    [TestMethod]
    public async Task WindowBlur_ReleasesHeldKeys()
    {
        await OpenGameAsync();
        await Page.Keyboard.DownAsync("Space");
        await WaitForStateAsync(s => s.HeldKeys.Contains("Space"));

        await Page.EvaluateAsync("() => window.dispatchEvent(new Event('blur'))");

        await WaitForStateAsync(s => s.HeldKeys.Count == 0);
    }
}
