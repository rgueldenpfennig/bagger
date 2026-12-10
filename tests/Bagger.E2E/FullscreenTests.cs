using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>A phone in landscape: the main menu and the pause screen offer full screen.</summary>
[TestClass]
public sealed class FullscreenTests : TouchTestBase
{
    private const string MainMenuButton = "item-main-menu-fullscreen";

    private async Task<bool> PageIsFullscreenAsync() => await Page.EvaluateAsync<bool>("() => document.fullscreenElement === document.documentElement");

    [TestMethod]
    public async Task Tap_EntersFullScreen_AndTappingAgainLeavesIt()
    {
        await OpenMainMenuAsync();
        var button = Page.GetByTestId(MainMenuButton);
        await Assertions.Expect(button).ToHaveTextAsync("Full screen");
        Assert.IsTrue((await GetStateAsync()).Display.FullscreenSupported);

        await button.TapAsync();

        await WaitForStateAsync(s => s.Display.Fullscreen);
        Assert.IsTrue(await PageIsFullscreenAsync(), "The whole page is in full screen, not only the canvas.");
        await Assertions.Expect(button).ToHaveTextAsync("Exit full screen");
        await Assertions.Expect(Page.GetByTestId("screen-main-menu")).ToBeVisibleAsync();

        await button.TapAsync();

        await WaitForStateAsync(s => !s.Display.Fullscreen);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.fullscreenElement === null"));
        await Assertions.Expect(button).ToHaveTextAsync("Full screen");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task LeavingWithTheBrowser_UpdatesTheStateAndTheLabel_AndKeepsPlaying()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId(MainMenuButton).TapAsync();
        await WaitForStateAsync(s => s.Display.Fullscreen);
        await Page.GetByTestId("item-main-menu-free-play").TapAsync();
        await WaitForStateAsync(s => s.GameState == "Playing");

        // Stands in for the browser's own gesture (back, swipe, Escape), which Playwright cannot perform.
        await Page.EvaluateAsync("() => document.exitFullscreen()");

        var state = await WaitForStateAsync(s => !s.Display.Fullscreen);
        Assert.AreEqual("Playing", state.GameState, "Leaving full screen does not pause.");
        await Page.Touchscreen.TapAsync(Viewport.Width / 2f, Viewport.Height / 2f);
        await WaitForStateAsync(s => s.TouchControlsVisible);
        await TapControlAsync("pause");
        await Assertions.Expect(Page.GetByTestId("item-pause-fullscreen")).ToHaveTextAsync("Full screen");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task PauseScreen_EntersFullScreen_AndLaysOutForTheNewSize()
    {
        await OpenGameWithTouchControlsAsync();
        await TapControlAsync("pause");

        await Page.GetByTestId("item-pause-fullscreen").TapAsync();

        await WaitForStateAsync(s => s.Display.Fullscreen);
        await Assertions.Expect(Page.GetByTestId("item-pause-fullscreen")).ToHaveTextAsync("Exit full screen");
        var size = await Page.EvaluateAsync<int[]>("() => [window.innerWidth, window.innerHeight]");
        await WaitForStateAsync(s => s.Width == size[0] * 2 && s.Height == size[1] * 2);
        Assert.AreEqual("Paused", (await GetStateAsync()).GameState);
    }
}

/// <summary>A desktop browser (fine pointer): the button helps players who do not know F11.</summary>
[TestClass]
public sealed class DesktopFullscreenTests : BrowserTest
{
    [TestMethod]
    public async Task Click_EntersFullScreen_AndClickingAgainLeavesIt()
    {
        await OpenMainMenuAsync();
        var button = Page.GetByTestId("item-main-menu-fullscreen");
        await Assertions.Expect(button).ToHaveTextAsync("Full screen");

        await button.ClickAsync();

        await WaitForStateAsync(s => s.Display.Fullscreen);
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.fullscreenElement === document.documentElement"));
        await Assertions.Expect(button).ToHaveTextAsync("Exit full screen");

        await button.ClickAsync();

        await WaitForStateAsync(s => !s.Display.Fullscreen);
        await Assertions.Expect(button).ToHaveTextAsync("Full screen");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task PauseScreen_EntersFullScreenWithTheKeyboard()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(Page.GetByTestId("screen-pause")).ToBeVisibleAsync();
        await Page.GetByTestId("item-pause-fullscreen").HoverAsync();
        await WaitForStateAsync(s => s.FocusedItem == "fullscreen");

        await Page.Keyboard.PressAsync("Enter");

        var state = await WaitForStateAsync(s => s.Display.Fullscreen);
        Assert.AreEqual("Paused", state.GameState);
        await Assertions.Expect(Page.GetByTestId("item-pause-fullscreen")).ToHaveTextAsync("Exit full screen");
    }
}

/// <summary>A landscape phone whose browser cannot put the page into full screen, like iPhone Safari.</summary>
[TestClass]
public sealed class UnsupportedFullscreenTests : TouchTestBase
{
    [TestInitialize]
    public async Task DisableFullscreenAsync() => await Page.AddInitScriptAsync(
        "Object.defineProperty(Document.prototype, 'fullscreenEnabled', { configurable: true, get: () => false });");

    [TestMethod]
    public async Task MainMenu_HasNoFullScreenButton()
    {
        await OpenMainMenuAsync();

        await Assertions.Expect(Page.GetByTestId("item-main-menu-free-play")).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByTestId("item-main-menu-fullscreen")).ToHaveCountAsync(0);
        Assert.IsFalse((await GetStateAsync()).Display.FullscreenSupported);
    }
}

/// <summary>
/// A landscape phone whose browser refuses full screen, as it does without a user gesture (e.g. a gamepad button) or by
/// policy. Playwright's own calls count as user gestures, so headless Chromium would grant every request: an init script
/// makes the request reject the way browsers do.
/// </summary>
[TestClass]
public sealed class RefusedFullscreenTests : TouchTestBase
{
    [TestInitialize]
    public async Task RefuseFullscreenAsync() => await Page.AddInitScriptAsync(
        "Element.prototype.requestFullscreen = function () { return Promise.reject(new TypeError('Permissions check failed')); };");

    [TestMethod]
    public async Task RefusedRequest_DoesNothingVisible_AndWarnsOnce()
    {
        var warnings = new List<string>();
        Page.Console += (_, message) =>
        {
            if (message.Type == "warning" && message.Text.Contains("full screen", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(message.Text);
            }
        };
        await OpenMainMenuAsync();

        await Page.RunAndWaitForConsoleMessageAsync(
            async () => await Page.GetByTestId("item-main-menu-fullscreen").TapAsync(),
            new PageRunAndWaitForConsoleMessageOptions
            {
                Predicate = message => message.Type == "warning" && message.Text.Contains("full screen", StringComparison.OrdinalIgnoreCase),
            });

        var state = await GetStateAsync();
        Assert.IsFalse(state.Display.Fullscreen);
        CollectionAssert.AreEqual(new[] { "main-menu" }, state.Screens.ToArray());
        await Assertions.Expect(Page.GetByTestId("item-main-menu-fullscreen")).ToHaveTextAsync("Full screen");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.fullscreenElement === null"));
        Assert.HasCount(1, warnings, string.Join(Environment.NewLine, warnings));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
