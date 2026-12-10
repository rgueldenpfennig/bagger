using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed class ScreenTests : BrowserTest
{
    [TestMethod]
    public async Task App_BootsIntoMainMenu()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.GameState == "MainMenu");

        CollectionAssert.AreEqual(new[] { "main-menu" }, state.Screens.ToArray());
        Assert.AreEqual("free-play", state.FocusedItem);
        var menu = Page.GetByTestId("screen-main-menu");
        Assert.IsTrue(await menu.IsVisibleAsync());
        Assert.AreEqual("dialog", await menu.GetAttributeAsync("role"));
        Assert.AreEqual("Bagger", await Page.GetByRole(AriaRole.Dialog, new() { Name = "Bagger" }).Locator("h1").TextContentAsync());
        var freePlay = Page.GetByTestId("item-main-menu-free-play");
        Assert.AreEqual("Free play", await freePlay.TextContentAsync());
        Assert.IsTrue(await freePlay.EvaluateAsync<bool>("button => document.activeElement === button"), "Free play should have the DOM focus.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task MainMenu_KeepsRenderingWithoutTicking()
    {
        await OpenMainMenuAsync();
        var first = await GetStateAsync();

        var later = await WaitForStateAsync(s => s.Frame > first.Frame + 10);

        Assert.AreEqual(0, later.Tick);
    }

    [TestMethod]
    public async Task FreePlay_StartsTheSimulationAndClosesTheMenu()
    {
        await OpenMainMenuAsync();

        await Page.GetByTestId("item-main-menu-free-play").ClickAsync();

        var playing = await WaitForStateAsync(s => s.GameState == "Playing");
        await WaitForStateAsync(s => s.Tick > playing.Tick + 10);
        Assert.IsEmpty(playing.Screens);
        Assert.IsTrue(await Page.GetByTestId("screen-main-menu").IsHiddenAsync());
        Assert.IsTrue(await Page.GetByTestId("game-canvas").EvaluateAsync<bool>("canvas => document.activeElement === canvas"), "Focus should return to the canvas.");
    }

    [TestMethod]
    public async Task Escape_PausesWhileFramesContinue_AndResumeContinues()
    {
        await OpenGameAsync();
        await WaitForStateAsync(s => s.Tick > 5);

        await Page.Keyboard.PressAsync("Escape");

        var paused = await WaitForStateAsync(s => s.GameState == "Paused");
        Assert.IsTrue(await Page.GetByTestId("screen-pause").IsVisibleAsync());
        var later = await WaitForStateAsync(s => s.Frame > paused.Frame + 10);
        Assert.AreEqual(paused.Tick, later.Tick, "No simulation ticks while paused.");

        await Page.GetByTestId("item-pause-resume").ClickAsync();

        await WaitForStateAsync(s => s.GameState == "Playing" && s.Tick > later.Tick);
        Assert.IsTrue(await Page.GetByTestId("screen-pause").IsHiddenAsync());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyP_Pauses()
    {
        await OpenGameAsync();

        await Page.Keyboard.PressAsync("KeyP");

        await WaitForStateAsync(s => s.GameState == "Paused");
    }

    [TestMethod]
    public async Task KeyboardOnly_ArrowDownAndEnter_ReturnToMainMenu()
    {
        await OpenMainMenuAsync();
        await Page.Keyboard.PressAsync("Enter");
        await WaitForStateAsync(s => s.GameState == "Playing");
        await Page.Keyboard.PressAsync("Escape");
        await WaitForStateAsync(s => s.GameState == "Paused" && s.FocusedItem == "resume");

        await Page.Keyboard.PressAsync("ArrowDown");
        await WaitForStateAsync(s => s.FocusedItem == "levels");
        await Page.Keyboard.PressAsync("ArrowDown");
        await WaitForStateAsync(s => s.FocusedItem == "settings");
        await Page.Keyboard.PressAsync("ArrowDown");
        await WaitForStateAsync(s => s.FocusedItem == "fullscreen");
        await Page.Keyboard.PressAsync("ArrowDown");
        await WaitForStateAsync(s => s.FocusedItem == "main-menu");
        var mainMenuButton = Page.GetByTestId("item-pause-main-menu");
        Assert.AreEqual("true", await mainMenuButton.GetAttributeAsync("data-focused"));
        Assert.IsTrue(await mainMenuButton.EvaluateAsync<bool>("button => document.activeElement === button"), "DOM focus follows the screen focus.");
        await Page.Keyboard.PressAsync("Enter");

        var state = await WaitForStateAsync(s => s.GameState == "MainMenu");
        CollectionAssert.AreEqual(new[] { "main-menu" }, state.Screens.ToArray());
        Assert.IsTrue(await Page.GetByTestId("screen-main-menu").IsVisibleAsync());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Space_ConfirmsFocusedItem()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("Escape");
        await WaitForStateAsync(s => s.GameState == "Paused");

        await Page.Keyboard.PressAsync("Space");

        var state = await WaitForStateAsync(s => s.GameState == "Playing");
        Assert.IsEmpty(state.Screens);
    }

    [TestMethod]
    public async Task WindowBlur_PausesTheGame()
    {
        await OpenGameAsync();

        await Page.EvaluateAsync("() => window.dispatchEvent(new Event('blur'))");

        var state = await WaitForStateAsync(s => s.GameState == "Paused");
        CollectionAssert.AreEqual(new[] { "pause" }, state.Screens.ToArray());
    }

    [TestMethod]
    public async Task PageHidden_PausesTheGame()
    {
        await OpenGameAsync();

        await Page.EvaluateAsync("""
            () => {
              Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'hidden' });
              document.dispatchEvent(new Event('visibilitychange'));
            }
            """);

        await WaitForStateAsync(s => s.GameState == "Paused");
    }

    [TestMethod]
    public async Task ModalScreen_IgnoresGameKeys()
    {
        await OpenMainMenuAsync();

        await Page.Keyboard.DownAsync("KeyW");

        var state = await GetStateAsync();
        Assert.IsEmpty(state.HeldKeys);
    }
}

[TestClass]
public sealed class SmallScreenTests : BrowserTest
{
    protected override ViewportSize Viewport => new() { Width = 640, Height = 360 };

    [TestMethod]
    public async Task Buttons_AreTouchSizedAndInsideTheViewport()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("Escape");
        await WaitForStateAsync(s => s.GameState == "Paused");

        foreach (var testId in new[] { "item-pause-resume", "item-pause-levels", "item-pause-settings", "item-pause-main-menu" })
        {
            var box = await Page.GetByTestId(testId).BoundingBoxAsync();
            Assert.IsNotNull(box, testId);
            Assert.IsGreaterThanOrEqualTo(44, box.Height, $"{testId} height");
            Assert.IsGreaterThanOrEqualTo(44, box.Width, $"{testId} width");
            Assert.IsTrue(box.Y >= 0 && box.Y + box.Height <= Viewport.Height, $"{testId} should be fully visible: {box.Y}..{box.Y + box.Height}");
        }

        var fontSize = await Page.GetByTestId("item-pause-resume").EvaluateAsync<string>("b => getComputedStyle(b).fontSize");
        Assert.IsGreaterThanOrEqualTo(16, double.Parse(fontSize.Replace("px", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public async Task MainMenuButton_IsTouchSized()
    {
        await OpenMainMenuAsync();

        var box = await Page.GetByTestId("item-main-menu-free-play").BoundingBoxAsync();

        Assert.IsNotNull(box);
        Assert.IsGreaterThanOrEqualTo(44, box.Height);
    }
}
