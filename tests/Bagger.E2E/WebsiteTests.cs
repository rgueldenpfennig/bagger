using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// Base class for tests of the website in <c>site/</c>, served at <c>/bagger/</c> with this build of the game
/// at <c>/bagger/play/</c>. Build the site first (<c>npm ci &amp;&amp; npm run build</c> in <c>site/</c>).
/// </summary>
public abstract partial class WebsiteTest : BrowserTest
{
    /// <summary>Every URL the page requested, in order.</summary>
    protected List<string> Requests { get; } = [];

    [TestInitialize]
    public void RequireBuiltSite()
    {
        if (E2EEnvironment.SiteRoot is null)
        {
            const string Message = "The website is not built: run `npm ci && npm run build` in site/ " +
                $"(or set {E2EEnvironment.SitePathVariable}).";
            if (string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Fail(Message);
            }

            Assert.Inconclusive(Message);
        }

        Page.Request += (_, request) => Requests.Add(request.Url);
    }

    /// <summary>Opens a site page (relative to <c>/bagger/</c>) and waits until it and its images have loaded.</summary>
    protected async Task OpenSiteAsync(string path = "")
    {
        await Page.GotoAsync(new Uri(E2EEnvironment.SiteUrl, path).ToString(), new PageGotoOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle,
        });
    }

    /// <summary>
    /// Waits until the page has navigated to the site page <paramref name="path"/> (relative to <c>/bagger/</c>).
    /// </summary>
    /// <remarks>
    /// Polls the page's URL instead of calling <c>Page.WaitForURLAsync</c> after the action: that checks the URL
    /// and only then listens for the navigation, so a navigation committing in between (as on a busy CI runner)
    /// is missed and the wait times out although the page is already there.
    /// </remarks>
    protected async Task ExpectSitePageAsync(string path) =>
        await Assertions.Expect(Page).ToHaveURLAsync(new Uri(E2EEnvironment.SiteUrl, path).ToString(),
            new PageAssertionsToHaveURLOptions { Timeout = 30_000 });

    /// <summary>The URL path of the current page, e.g. <c>/bagger/de/</c>.</summary>
    protected string CurrentPath => new Uri(Page.Url).AbsolutePath;

    protected void AssertNoPageErrors() => Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));

    [GeneratedRegex(@"^\d+\.\d+\.\d+$")]
    protected static partial Regex ReleaseVersion();
}

[TestClass]
public sealed class WebsiteTests : WebsiteTest
{
    [TestMethod]
    public async Task HomePage_ShowsTitleVersionAndPlayLink()
    {
        await OpenSiteAsync();

        Assert.AreEqual("en", await Page.Locator("html").GetAttributeAsync("lang"));
        Assert.AreEqual("Bagger", await Page.GetByTestId("site-title").TextContentAsync());
        var version = await Page.GetByTestId("release").GetAttributeAsync("data-version");
        Assert.IsNotNull(version);
        Assert.MatchesRegex(ReleaseVersion(), version);
        Assert.AreEqual($"Version {version}", await Page.GetByTestId("release-version").TextContentAsync());
        Assert.EndsWith($"/releases/tag/v{version}", await Page.GetByTestId("release-notes").GetAttributeAsync("href") ?? "");
        Assert.AreEqual("/bagger/play/", await Page.GetByTestId("play-now").GetAttributeAsync("href"));
        Assert.AreEqual("Play now", (await Page.GetByTestId("play-now").TextContentAsync())?.Trim());
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task PlayNow_BootsTheGame()
    {
        await OpenSiteAsync();

        await Page.GetByTestId("play-now").ClickAsync();

        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });
        Assert.AreEqual("/bagger/play/", CurrentPath);
        await WaitForStateAsync(s => s.GameState == "MainMenu");
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task LanguageSwitch_ReachesTheGermanPageAndBack()
    {
        await OpenSiteAsync();

        await Page.GetByTestId("language-de").ClickAsync();
        await ExpectSitePageAsync("de/");
        Assert.AreEqual("de", await Page.Locator("html").GetAttributeAsync("lang"));
        Assert.AreEqual("Jetzt spielen", (await Page.GetByTestId("play-now").TextContentAsync())?.Trim());
        Assert.AreEqual("page", await Page.GetByTestId("language-de").GetAttributeAsync("aria-current"));

        await Page.GetByTestId("language-en").ClickAsync();
        await ExpectSitePageAsync("");
        Assert.AreEqual("en", await Page.Locator("html").GetAttributeAsync("lang"));
        Assert.AreEqual("Play now", (await Page.GetByTestId("play-now").TextContentAsync())?.Trim());
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task Pages_RequestOnlyTheirOwnOrigin()
    {
        await OpenSiteAsync();
        await OpenSiteAsync("de/");
        await Page.GetByTestId("play-now").ClickAsync();
        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });

        // No fonts, CDNs, analytics or embeds: everything comes from the site itself (data: and blob: URLs
        // never leave the browser).
        var origin = E2EEnvironment.BaseUrl.GetLeftPart(UriPartial.Authority);
        var foreign = Requests
            .Where(url => !url.StartsWith(origin + "/", StringComparison.Ordinal))
            .Where(url => !url.StartsWith("data:", StringComparison.Ordinal) && !url.StartsWith("blob:", StringComparison.Ordinal))
            .ToList();
        Assert.IsNotEmpty(Requests);
        Assert.IsEmpty(foreign, string.Join(Environment.NewLine, foreign));
        Assert.IsEmpty(await Page.Context.CookiesAsync(), "The site and the game set no cookies.");
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task Game_OnTheSharedPagesOrigin_StoresOnlyPrefixedKeys()
    {
        await OpenSiteAsync("play/");
        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });

        await Page.GetByTestId("item-main-menu-settings").ClickAsync();
        await Page.GetByTestId("item-settings-language-1").ClickAsync();
        await WaitForStateAsync(s => s.Language == "de");

        // All github.io project sites of the account share one origin and its localStorage.
        var keys = await Page.EvaluateAsync<string[]>("() => Object.keys(localStorage)");
        Assert.IsNotEmpty(keys, "Changing a setting stores it.");
        foreach (var key in keys)
        {
            Assert.StartsWith("bagger.", key);
        }
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task HomePage_WeighsAtMost500KB()
    {
        await OpenSiteAsync();

        // The page and everything it loaded, as the browser measured it (the larger of the bytes sent and
        // the decoded content, so compression on the test server cannot hide weight).
        var bytes = await Page.EvaluateAsync<long>("""
            () => [...performance.getEntriesByType('navigation'), ...performance.getEntriesByType('resource')]
              .reduce((sum, e) => sum + Math.max(e.transferSize, e.decodedBodySize), 0)
            """);
        Assert.IsGreaterThan(0L, bytes);
        Assert.IsLessThanOrEqualTo(500 * 1024L, bytes, $"The home page loaded {bytes} bytes.");
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task HomePage_IsUsableWithTheKeyboard()
    {
        await OpenSiteAsync();

        // The first Tab reaches the skip link; Tab moves on to the Play button, and Enter follows it.
        await Page.Keyboard.PressAsync("Tab");
        Assert.AreEqual("skip-link", await Page.EvaluateAsync<string>("() => document.activeElement.className"));
        for (var i = 0; i < 10 && await Page.EvaluateAsync<string?>("() => document.activeElement.dataset.testid") != "play-now"; i++)
        {
            await Page.Keyboard.PressAsync("Tab");
        }

        Assert.AreEqual("play-now", await Page.EvaluateAsync<string?>("() => document.activeElement.dataset.testid"));
        await Page.Keyboard.PressAsync("Enter");
        await ExpectSitePageAsync("play/");
        AssertNoPageErrors();
    }

    [TestMethod]
    public async Task HomePage_DescribesEveryImage()
    {
        await OpenSiteAsync();

        Assert.AreEqual(0, await Page.Locator("img:not([alt])").CountAsync(), "Every image has an alt attribute.");
        var screenshotAlt = await Page.Locator("figure.screenshot img").GetAttributeAsync("alt");
        Assert.IsFalse(string.IsNullOrWhiteSpace(screenshotAlt), "The screenshot is described.");
        Assert.AreEqual(1, await Page.Locator("h1").CountAsync());
        Assert.AreEqual(1, await Page.Locator("main").CountAsync());
    }
}

[TestClass]
public sealed class WebsitePhoneTests : WebsiteTest
{
    protected override ViewportSize Viewport => new() { Width = 360, Height = 740 };

    protected override bool HasTouch => true;

    [TestMethod]
    public async Task HomePage_FitsAPhoneScreen()
    {
        await OpenSiteAsync();

        var overflow = await Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - window.innerWidth");
        Assert.IsLessThanOrEqualTo(0, overflow, "The page scrolls sideways on a phone.");
        Assert.IsTrue(await Page.GetByTestId("play-now").IsVisibleAsync());
        var box = await Page.GetByTestId("play-now").BoundingBoxAsync();
        Assert.IsNotNull(box);
        Assert.IsLessThanOrEqualTo(360f, box.X + box.Width);
        AssertNoPageErrors();
    }
}
