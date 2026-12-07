using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed partial class FrameRateTests : BrowserTest
{
    [GeneratedRegex(@"^\d+ FPS$")]
    private static partial Regex MeasuredReadout();

    [TestMethod]
    public async Task F3_TogglesFrameRateReadout()
    {
        await OpenGameAsync();
        var readout = Page.GetByTestId("frame-rate");
        Assert.IsTrue(await readout.IsHiddenAsync(), "The readout starts hidden.");

        await Page.Keyboard.PressAsync("F3");

        await WaitForStateAsync(s => s.ShowFrameRate && s.FramesPerSecond > 0);
        await Assertions.Expect(readout).ToHaveTextAsync(MeasuredReadout());

        await Page.Keyboard.PressAsync("F3");

        await Assertions.Expect(readout).ToBeHiddenAsync();
        var state = await GetStateAsync();
        Assert.IsFalse(state.ShowFrameRate);
        Assert.AreEqual("Playing", state.GameState, "F3 must not pause or reach the game.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task F3_WorksOnTheMainMenu()
    {
        await OpenMainMenuAsync();

        await Page.Keyboard.PressAsync("F3");

        await Assertions.Expect(Page.GetByTestId("frame-rate")).ToBeVisibleAsync();
        Assert.AreEqual("MainMenu", (await GetStateAsync()).GameState);
    }
}
