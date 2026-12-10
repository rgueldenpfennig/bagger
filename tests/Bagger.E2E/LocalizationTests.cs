using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed class GermanLocaleTests : BrowserTest
{
    protected override string Locale => "de-DE";

    [TestMethod]
    public async Task MainMenu_IsGermanAndMetric()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.GameState == "MainMenu");

        Assert.AreEqual("de", state.Language);
        Assert.AreEqual("Metric", state.UnitSystem);
        Assert.AreEqual("Freies Spiel", await Page.GetByTestId("item-main-menu-free-play").TextContentAsync());
        Assert.AreEqual("Einstellungen", await Page.GetByTestId("item-main-menu-settings").TextContentAsync());
        Assert.AreEqual("de", await Page.EvaluateAsync<string>("() => document.documentElement.lang"));
        Assert.AreEqual("Bagger-Spiel", await Page.GetByTestId("game-canvas").GetAttributeAsync("aria-label"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task WithoutWebGl2_ShowsTranslatedMessage()
    {
        await Page.AddInitScriptAsync("""
            const getContext = HTMLCanvasElement.prototype.getContext;
            HTMLCanvasElement.prototype.getContext = function (type, ...args) {
              return type === 'webgl2' ? null : getContext.call(this, type, ...args);
            };
            """);

        await Page.GotoAsync("./");

        await Assertions.Expect(Page.GetByTestId("status")).ToHaveTextAsync("Dieser Browser unterstützt kein WebGL2.", new() { Timeout = 60_000 });
    }
}

[TestClass]
public sealed class UsLocaleTests : BrowserTest
{
    protected override string Locale => "en-US";

    [TestMethod]
    public async Task MainMenu_IsEnglishAndImperial()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.GameState == "MainMenu");

        Assert.AreEqual("en", state.Language);
        Assert.AreEqual("Imperial", state.UnitSystem);
        Assert.AreEqual("Free play", await Page.GetByTestId("item-main-menu-free-play").TextContentAsync());
        Assert.AreEqual("en", await Page.EvaluateAsync<string>("() => document.documentElement.lang"));
        Assert.AreEqual("Bagger game", await Page.GetByTestId("game-canvas").GetAttributeAsync("aria-label"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}

[TestClass]
public sealed class SettingsTests : BrowserTest
{
    protected override string Locale => "en-US";

    [TestMethod]
    public async Task SwitchingLanguageAndUnits_UpdatesVisibleTextsImmediately()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-settings").ClickAsync();
        var settings = Page.GetByTestId("screen-settings");
        await Assertions.Expect(settings.Locator("h1")).ToHaveTextAsync("Settings");
        Assert.AreEqual("English", await Page.GetByTestId("item-settings-language-0").TextContentAsync());
        Assert.AreEqual("Deutsch", await Page.GetByTestId("item-settings-language-1").TextContentAsync());
        Assert.AreEqual("true", await Page.GetByTestId("item-settings-units-1").GetAttributeAsync("aria-checked"));

        await Page.GetByTestId("item-settings-language-1").ClickAsync();

        await Assertions.Expect(settings.Locator("h1")).ToHaveTextAsync("Einstellungen");
        await Assertions.Expect(Page.GetByTestId("item-settings-back")).ToHaveTextAsync("Zurück");
        await Assertions.Expect(Page.GetByTestId("item-settings-units-0")).ToHaveTextAsync("Metrisch");
        Assert.AreEqual("English", await Page.GetByTestId("item-settings-language-0").TextContentAsync(), "Each language in its own name.");
        Assert.AreEqual("de", await Page.EvaluateAsync<string>("() => document.documentElement.lang"));

        await Page.GetByTestId("item-settings-units-0").ClickAsync();

        var state = await WaitForStateAsync(s => s.UnitSystem == "Metric");
        Assert.AreEqual("de", state.Language);
        Assert.AreEqual("true", await Page.GetByTestId("item-settings-units-0").GetAttributeAsync("aria-checked"));

        await Page.GetByTestId("item-settings-back").ClickAsync();

        await Assertions.Expect(Page.GetByTestId("item-main-menu-free-play")).ToHaveTextAsync("Freies Spiel");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyboardOnly_SettingsFromPause_TranslatesThePauseScreen()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("Escape");
        await WaitForStateAsync(s => s.GameState == "Paused" && s.FocusedItem == "resume");
        await Page.Keyboard.PressAsync("ArrowDown"); // Levels
        await Page.Keyboard.PressAsync("ArrowDown"); // Settings
        await Page.Keyboard.PressAsync("Enter");
        await WaitForStateAsync(s => s.Screens.SequenceEqual(new[] { "pause", "settings" }) && s.FocusedItem == "language");

        await Page.Keyboard.PressAsync("ArrowRight");
        await WaitForStateAsync(s => s.Language == "de");
        await Page.Keyboard.PressAsync("Escape");

        var state = await WaitForStateAsync(s => s.Screens.SequenceEqual(new[] { "pause" }));
        Assert.AreEqual("Paused", state.GameState);
        await Assertions.Expect(Page.GetByTestId("screen-pause").Locator("h1")).ToHaveTextAsync("Pause");
        await Assertions.Expect(Page.GetByTestId("item-pause-resume")).ToHaveTextAsync("Weiterspielen");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Choices_PersistAfterReload()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-settings").ClickAsync();
        await Page.GetByTestId("item-settings-language-1").ClickAsync();
        await Page.GetByTestId("item-settings-units-0").ClickAsync();
        await WaitForStateAsync(s => s.Language == "de" && s.UnitSystem == "Metric");

        await Page.ReloadAsync();
        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });

        var state = await GetStateAsync();
        Assert.AreEqual("de", state.Language);
        Assert.AreEqual("Metric", state.UnitSystem);
        CollectionAssert.AreEqual(new[] { "main-menu" }, state.Screens.ToArray());
        Assert.AreEqual("Freies Spiel", await Page.GetByTestId("item-main-menu-free-play").TextContentAsync());
        Assert.AreEqual(
            """{"version":1,"language":"de","unitSystem":"Metric","masterVolume":80,"effectsVolume":100,"muted":false}""",
            await Page.EvaluateAsync<string>("() => localStorage.getItem('bagger.settings')"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}

/// <summary>Screens must tolerate about 30 % longer text (translations) on a small landscape phone.</summary>
[TestClass]
public sealed class LongTextLayoutTests : BrowserTest
{
    protected override ViewportSize Viewport => new() { Width = 640, Height = 360 };

    protected override string Locale => "de-DE";

    // Lengthens every text of the open screen by 30 % (without spaces, like a long German compound word),
    // then lists every heading, label or button that is clipped, overflows or leaves the viewport.
    private const string LengthenAndFindClipping = """
        dialog => {
          const walker = document.createTreeWalker(dialog, NodeFilter.SHOW_TEXT);
          const texts = [];
          while (walker.nextNode()) texts.push(walker.currentNode);
          for (const text of texts) {
            text.textContent += 'x'.repeat(Math.ceil(text.textContent.length * 0.3));
          }
          const problems = [];
          if (dialog.scrollHeight > dialog.clientHeight + 1) problems.push(`dialog scrolls: ${dialog.scrollHeight} > ${dialog.clientHeight}`);
          for (const node of dialog.querySelectorAll('h1, button, .screen-options-label')) {
            const name = node.dataset.testid || node.className || node.tagName.toLowerCase();
            if (node.scrollWidth > node.clientWidth + 1) problems.push(`${name} overflows horizontally`);
            if (node.scrollHeight > node.clientHeight + 1) problems.push(`${name} overflows vertically`);
            const box = node.getBoundingClientRect();
            if (box.left < 0 || box.top < 0 || box.right > innerWidth || box.bottom > innerHeight) problems.push(`${name} leaves the viewport`);
          }
          return problems;
        }
        """;

    [TestMethod]
    public async Task MainMenu_ToleratesLongerText()
    {
        await OpenMainMenuAsync();

        await AssertNoClippingAsync("main-menu");
    }

    [TestMethod]
    public async Task PauseScreen_ToleratesLongerText()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("Escape");
        await WaitForStateAsync(s => s.GameState == "Paused");

        await AssertNoClippingAsync("pause");
    }

    [TestMethod]
    public async Task SettingsScreen_ToleratesLongerText()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-settings").ClickAsync();
        await WaitForStateAsync(s => s.Screens.Contains("settings"));

        await AssertNoClippingAsync("settings");
    }

    private async Task AssertNoClippingAsync(string screenId)
    {
        var problems = await Page.GetByTestId($"screen-{screenId}").EvaluateAsync<string[]>(LengthenAndFindClipping);

        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
    }
}
