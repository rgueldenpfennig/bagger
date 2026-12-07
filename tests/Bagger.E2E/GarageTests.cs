using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed class GarageTests : BrowserTest
{
    // en-US defaults to imperial units: 0.7 m³ ≈ 0.9 yd³, 0.9 m³ ≈ 1.2 yd³ (no-break space before the unit).
    private static readonly string[] Undercarriages = ["Tracked", "Wheeled"];
    private static readonly string[] Tools = ["Bucket · 0.9 yd³", "Ditch bucket · 1.2 yd³"];

    [TestMethod]
    public async Task DefaultLoad_IsTrackedWithBucketAndTheMenuClosed()
    {
        await OpenGameAsync();

        var state = await WaitForStateAsync(s => s.Frame > 0);

        Assert.IsNotNull(state.Excavator);
        Assert.AreEqual("tracked", state.Excavator.Undercarriage);
        Assert.AreEqual("bucket", state.Excavator.Tool);
        Assert.AreEqual(1, state.Excavator.SpawnCount);
        Assert.AreEqual(new PointState(0, 0, 0), state.Excavator.Position);
        Assert.IsGreaterThan(0f, state.Excavator.ToolTip.Y, "The bucket starts above the ground.");
        Assert.IsFalse(state.MenuOpen);
        Assert.IsTrue(await Page.GetByTestId("garage-button").IsVisibleAsync());
        Assert.AreEqual("Garage (M)", await Page.GetByTestId("garage-button").TextContentAsync());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task GarageButton_OpensTheGarage_AndRespawnAppliesTheSelection()
    {
        await OpenGameAsync();

        await Page.GetByTestId("garage-button").ClickAsync();

        await WaitForStateAsync(s => s.MenuOpen);
        Assert.IsTrue(await Page.GetByTestId("screen-garage").IsVisibleAsync());
        Assert.IsTrue(await Page.GetByTestId("garage-button").IsHiddenAsync(), "The corner button hides while a screen is open.");
        Assert.AreEqual("true", await Page.GetByTestId("item-garage-undercarriage-0").GetAttributeAsync("aria-checked"), "Tracked is preselected.");
        Assert.AreEqual("true", await Page.GetByTestId("item-garage-tool-0").GetAttributeAsync("aria-checked"), "Bucket is preselected.");

        await Page.GetByTestId("item-garage-undercarriage-1").ClickAsync();
        await Page.GetByTestId("item-garage-tool-1").ClickAsync();
        await Page.GetByTestId("item-garage-respawn").ClickAsync();

        var state = await WaitForStateAsync(s => !s.MenuOpen);
        Assert.AreEqual("wheeled", state.Excavator?.Undercarriage);
        Assert.AreEqual("ditch-bucket", state.Excavator?.Tool);
        Assert.AreEqual(2, state.Excavator?.SpawnCount);
        Assert.IsTrue(await Page.GetByTestId("screen-garage").IsHiddenAsync());
        Assert.IsTrue(await IsCanvasFocusedAsync(), "Focus returns to the canvas.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyM_OpensAndEscapeCloses_ReturningFocusToTheCanvas()
    {
        await OpenGameAsync();

        await Page.Keyboard.PressAsync("KeyM");

        var open = await WaitForStateAsync(s => s.MenuOpen);
        CollectionAssert.AreEqual(new[] { "garage" }, open.Screens.ToArray());
        Assert.AreEqual("undercarriage", open.FocusedItem);
        Assert.IsTrue(await Page.GetByTestId("screen-garage").IsVisibleAsync());

        await Page.Keyboard.PressAsync("Escape");

        var closed = await WaitForStateAsync(s => !s.MenuOpen);
        Assert.AreEqual("Playing", closed.GameState, "Escape closes the garage instead of pausing.");
        Assert.AreEqual(1, closed.Excavator?.SpawnCount, "Closing does not respawn.");
        Assert.IsTrue(await Page.GetByTestId("screen-garage").IsHiddenAsync());
        Assert.IsTrue(await IsCanvasFocusedAsync(), "Focus returns to the canvas.");
    }

    [TestMethod]
    public async Task KeyM_ClosesTheGarageAgain()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("KeyM");
        await WaitForStateAsync(s => s.MenuOpen);

        await Page.Keyboard.PressAsync("KeyM");

        await WaitForStateAsync(s => !s.MenuOpen && s.Screens.Count == 0);
        Assert.IsTrue(await IsCanvasFocusedAsync());
    }

    [TestMethod]
    public async Task Garage_OffersExactlyTheCatalogEntries()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("KeyM");
        await WaitForStateAsync(s => s.MenuOpen);

        CollectionAssert.AreEqual(Undercarriages, await OptionTextsAsync("item-garage-undercarriage"));
        CollectionAssert.AreEqual(Tools, await OptionTextsAsync("item-garage-tool"));
    }

    [TestMethod]
    public async Task GameKeys_AreIgnoredWhileTheGarageIsOpen()
    {
        await OpenGameAsync();
        await Page.Keyboard.DownAsync("KeyW");
        await WaitForStateAsync(s => s.HeldKeys.Contains("KeyW"));

        await Page.Keyboard.PressAsync("KeyM");

        var state = await WaitForStateAsync(s => s.MenuOpen);
        Assert.IsEmpty(state.HeldKeys, "Opening the garage releases held keys.");
        await Page.Keyboard.DownAsync("KeyA");
        Assert.IsEmpty((await GetStateAsync()).HeldKeys);
    }

    private async Task<string[]> OptionTextsAsync(string groupTestId) =>
        [.. await Page.GetByTestId(groupTestId).Locator("[role=radio]").AllTextContentsAsync()];

    private async Task<bool> IsCanvasFocusedAsync() =>
        await Page.GetByTestId("game-canvas").EvaluateAsync<bool>("canvas => document.activeElement === canvas");
}

[TestClass]
public sealed class GermanGarageTests : BrowserTest
{
    protected override string Locale => "de-DE";

    [TestMethod]
    public async Task Garage_UsesGermanTradeTermsAndMetricUnits()
    {
        await OpenGameAsync();

        await Page.Keyboard.PressAsync("KeyM");

        await WaitForStateAsync(s => s.MenuOpen);
        var undercarriage = Page.GetByTestId("item-garage-undercarriage");
        Assert.AreEqual("Unterwagen", await undercarriage.Locator(".screen-options-label").TextContentAsync());
        CollectionAssert.AreEqual(new[] { "Raupenfahrwerk", "Radfahrwerk" }, (await undercarriage.Locator("[role=radio]").AllTextContentsAsync()).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Tieflöffel · 0,7 m³", "Grabenräumlöffel · 0,9 m³" },
            (await Page.GetByTestId("item-garage-tool").Locator("[role=radio]").AllTextContentsAsync()).ToArray());
        Assert.AreEqual("Neu aufstellen", await Page.GetByTestId("item-garage-respawn").TextContentAsync());
    }
}

[TestClass]
public sealed class SmallScreenGarageTests : BrowserTest
{
    protected override ViewportSize Viewport => new() { Width = 640, Height = 360 };

    protected override string Locale => "de-DE"; // The longest labels.

    protected override bool HasTouch => true;

    [TestMethod]
    public async Task Garage_FitsALandscapePhoneWithTouchSizedButtons()
    {
        await OpenGameAsync();
        var corner = await Page.GetByTestId("garage-button").BoundingBoxAsync();
        Assert.IsNotNull(corner);
        Assert.IsTrue(corner.Width >= 44 && corner.Height >= 44, $"Garage button {corner.Width}×{corner.Height}");

        await Page.GetByTestId("garage-button").TapAsync();

        await WaitForStateAsync(s => s.MenuOpen);
        var dialog = Page.GetByTestId("screen-garage");
        var scrolls = await dialog.EvaluateAsync<bool>("d => d.scrollHeight > d.clientHeight");
        Assert.IsFalse(scrolls, "The garage fits without scrolling.");
        foreach (var button in await dialog.Locator("button").AllAsync())
        {
            var box = await button.BoundingBoxAsync();
            Assert.IsNotNull(box);
            Assert.IsTrue(box.Width >= 44 && box.Height >= 44, $"{await button.TextContentAsync()}: {box.Width}×{box.Height}");
            Assert.IsTrue(box.Y >= 0 && box.Y + box.Height <= Viewport.Height && box.X >= 0 && box.X + box.Width <= Viewport.Width, $"{await button.TextContentAsync()} is cut off.");
        }
    }
}
