using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>Bounding box of an element in CSS pixels.</summary>
public sealed record Box(double Left, double Top, double Right, double Bottom)
{
    public bool Intersects(Box other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

/// <summary>Helpers shared by the HUD tests at different viewport sizes.</summary>
public abstract class HudTestBase : BrowserTest
{
    protected async Task<Box> BoxOfAsync(string testId)
    {
        var box = await Page.EvaluateAsync<double[]>(
            "id => { const r = document.querySelector(`[data-testid=${id}]`).getBoundingClientRect(); return [r.left, r.top, r.right, r.bottom]; }",
            testId);
        return new Box(box[0], box[1], box[2], box[3]);
    }

    /// <summary>Asserts the panel sits in the lower right corner and fits inside the viewport.</summary>
    protected async Task AssertInLowerRightCornerAsync()
    {
        var panel = await BoxOfAsync("help-panel");
        Assert.IsLessThanOrEqualTo(16.0, Viewport.Width - panel.Right, $"Right edge within 1 rem: {panel}.");
        Assert.IsLessThanOrEqualTo(16.0, Viewport.Height - panel.Bottom, $"Bottom edge within 1 rem: {panel}.");
        Assert.IsGreaterThanOrEqualTo(0.0, panel.Left, $"Fits horizontally: {panel}.");
        Assert.IsGreaterThanOrEqualTo(0.0, panel.Top, $"Fits vertically: {panel}.");
        Assert.IsLessThanOrEqualTo((double)Viewport.Width, panel.Right);
        Assert.IsLessThanOrEqualTo((double)Viewport.Height, panel.Bottom);
    }
}

[TestClass]
public sealed partial class HudTests : HudTestBase
{
    [GeneratedRegex(@"^0\.0\s?mph$")]
    private static partial Regex StandingStill();

    [TestMethod]
    public async Task KeyH_HidesAndShowsTheHelpPanel()
    {
        await OpenGameAsync();
        var panel = Page.GetByTestId("help-panel");
        await Assertions.Expect(panel).ToBeVisibleAsync();
        Assert.IsTrue((await GetStateAsync()).KeyHelpVisible, "Shown on first load.");
        await Assertions.Expect(panel.GetByTestId("help-row-key-help").Locator("kbd")).ToHaveTextAsync("H");

        await Page.Keyboard.PressAsync("KeyH");

        await Assertions.Expect(panel).ToBeHiddenAsync();
        Assert.IsFalse((await GetStateAsync()).KeyHelpVisible);
        await Assertions.Expect(Page.GetByTestId("hud")).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("KeyH");

        await Assertions.Expect(panel).ToBeVisibleAsync();
        Assert.IsTrue((await GetStateAsync()).KeyHelpVisible);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HelpPanel_IsSemiTransparentNonModalAndReadableInTheLowerRightCorner()
    {
        await OpenGameAsync();
        await Assertions.Expect(Page.GetByTestId("help-panel")).ToBeVisibleAsync();

        await AssertInLowerRightCornerAsync();
        // Text contrast against the panel, over the brightest and the darkest scene behind it.
        var style = await Page.EvaluateAsync<double[]>("""
            () => {
              const panel = document.querySelector('[data-testid=help-panel]');
              const parse = (color) => { const [r, g, b, a = 1] = color.match(/[\d.]+/g).map(Number); return [r, g, b, a]; };
              const linear = (v) => { v /= 255; return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
              const luminance = ([r, g, b]) => 0.2126 * linear(r) + 0.7152 * linear(g) + 0.0722 * linear(b);
              const over = ([r, g, b, a], base) => [r, g, b].map((v, i) => v * a + base[i] * (1 - a));
              const contrast = (x, y) => { const [hi, lo] = [luminance(x), luminance(y)].sort((p, q) => q - p); return (hi + 0.05) / (lo + 0.05); };
              const background = parse(getComputedStyle(panel).backgroundColor);
              let minimum = Infinity;
              for (const node of panel.querySelectorAll('h2, caption, th, td, kbd')) {
                for (const scene of [[255, 255, 255], [0, 0, 0]]) {
                  const behind = over(background, scene);
                  minimum = Math.min(minimum, contrast(over(parse(getComputedStyle(node).color), behind), behind));
                }
              }
              const focusInside = panel.contains(document.activeElement) || document.getElementById('hud').contains(document.activeElement);
              return [background[3], minimum, getComputedStyle(panel).pointerEvents === 'none' ? 1 : 0, focusInside ? 1 : 0];
            }
            """);
        Assert.IsTrue(style[0] is >= 0.4 and <= 0.7, $"Background alpha {style[0]} lets the scene show through.");
        Assert.IsGreaterThanOrEqualTo(4.5, style[1], "Text contrast against the panel.");
        Assert.AreEqual(1.0, style[2], "The panel never catches clicks or taps.");
        Assert.AreEqual(0.0, style[3], "The overlay never takes the focus.");
        Assert.AreEqual("region", await Page.GetByTestId("help-panel").GetAttributeAsync("role"));
        await Assertions.Expect(Page.GetByRole(AriaRole.Region, new() { Name = "Controls" })).ToBeVisibleAsync();
        Assert.AreEqual("polite", await Page.GetByTestId("hud").GetAttributeAsync("aria-live"));
    }

    [TestMethod]
    public async Task KeyW_DrivesAndShowsTheSpeedWhileHudAndPanelAreShown()
    {
        await OpenGameAsync();
        await Assertions.Expect(Page.GetByTestId("help-panel")).ToBeVisibleAsync();
        var speed = Page.GetByTestId("hud-speed");
        await Assertions.Expect(speed).ToHaveTextAsync(StandingStill());

        await Page.Keyboard.DownAsync("KeyW");

        await WaitForStateAsync(s => s.Excavator!.Position.X > 0.5f && s.Excavator.Speed > 0);
        await Assertions.Expect(speed).Not.ToHaveTextAsync(StandingStill());
        await Assertions.Expect(speed).ToHaveTextAsync(new Regex(@"^\d+(\.\d)?\s?mph$"));
        await Page.Keyboard.UpAsync("KeyW");
        await Page.Keyboard.DownAsync("KeyQ");
        await WaitForStateAsync(s => s.Excavator!.Joints.Swing > 0.2f);
        Assert.IsTrue((await GetStateAsync()).KeyHelpVisible);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Escape_PausesAndThePanelReturnsAfterResuming()
    {
        await OpenGameAsync();
        var panel = Page.GetByTestId("help-panel");
        await Assertions.Expect(panel).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("Escape");

        var paused = await WaitForStateAsync(s => s.GameState == "Paused");
        Assert.IsFalse(paused.KeyHelpVisible);
        await Assertions.Expect(panel).ToBeHiddenAsync();
        await Assertions.Expect(Page.GetByTestId("hud")).ToBeHiddenAsync();

        await Page.Keyboard.PressAsync("Escape");

        await WaitForStateAsync(s => s.GameState == "Playing" && s.KeyHelpVisible);
        await Assertions.Expect(panel).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByTestId("hud")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task KeyT_ChangesTheHudTool()
    {
        await OpenGameAsync();
        var tool = Page.GetByTestId("hud-tool");
        await Assertions.Expect(tool).ToHaveTextAsync("Bucket");
        await Assertions.Expect(Page.GetByTestId("hud-fill")).ToBeHiddenAsync();

        await Page.Keyboard.PressAsync("KeyT");

        await Assertions.Expect(tool).ToHaveTextAsync("Ditch bucket");
        await Assertions.Expect(Page.GetByTestId("hud-camera")).ToHaveTextAsync("Chase");
    }
}

/// <summary>The HUD and key help on a 640 × 360 landscape phone.</summary>
[TestClass]
public sealed class HudSmallViewportTests : HudTestBase
{
    protected override ViewportSize Viewport => new() { Width = 640, Height = 360 };

    [TestMethod]
    public async Task HelpPanel_FitsWithoutOverlappingTheGarageButtonOrTheHud()
    {
        await OpenGameAsync();
        await Assertions.Expect(Page.GetByTestId("help-panel")).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByTestId("garage-button")).ToBeVisibleAsync();

        await AssertInLowerRightCornerAsync();
        var panel = await BoxOfAsync("help-panel");
        var garage = await BoxOfAsync("garage-button");
        var hud = await BoxOfAsync("hud");
        Assert.IsFalse(panel.Intersects(garage), $"Panel {panel} overlaps the garage button {garage}.");
        Assert.IsFalse(panel.Intersects(hud), $"Panel {panel} overlaps the HUD {hud}.");
        Assert.IsFalse(hud.Intersects(garage), $"HUD {hud} overlaps the garage button {garage}.");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("""
            () => [...document.querySelectorAll('[data-testid=help-panel] tr')].every(row => row.getBoundingClientRect().bottom <= window.innerHeight)
            """), "Every row is visible.");
    }
}

/// <summary>The help panel in German.</summary>
[TestClass]
public sealed class GermanHudTests : HudTestBase
{
    protected override string Locale => "de-DE";

    [TestMethod]
    public async Task HelpPanel_ShowsGermanGroupAndActionNames()
    {
        await OpenGameAsync();
        var panel = Page.GetByTestId("help-panel");

        await Assertions.Expect(panel.Locator("h2")).ToHaveTextAsync("Steuerung");
        await Assertions.Expect(panel.GetByTestId("help-group-driving").Locator("caption")).ToHaveTextAsync("Fahren");
        await Assertions.Expect(panel.GetByTestId("help-group-house-arm").Locator("caption")).ToHaveTextAsync("Oberwagen & Arm");
        await Assertions.Expect(panel.GetByTestId("help-row-drive").Locator("th")).ToHaveTextAsync("Vor / zurück");
        await Assertions.Expect(panel.GetByTestId("help-row-pause").Locator("td")).ToHaveTextAsync("Esc, P");
        await Assertions.Expect(Page.GetByTestId("hud-tool")).ToHaveTextAsync("Tieflöffel");
        await Assertions.Expect(Page.GetByTestId("hud-speed")).ToHaveTextAsync(new Regex(@"^0,0\s?km/h$"));
        Assert.AreEqual("Maschine", await Page.GetByTestId("hud").GetAttributeAsync("aria-label"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
