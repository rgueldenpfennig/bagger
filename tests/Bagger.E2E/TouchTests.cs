using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// A phone in landscape (844 × 390, touch, mobile, device pixel ratio 3). Taps go through Playwright's touchscreen;
/// drags dispatch <c>PointerEvent</c>s with <c>pointerType: 'touch'</c> on the canvas, which is where the game listens.
/// </summary>
public abstract class TouchTestBase : HudTestBase
{
    protected override ViewportSize Viewport => new() { Width = 844, Height = 390 };

    protected override bool HasTouch => true;

    protected override bool IsMobile => true;

    protected override float? DeviceScaleFactor => 3;

    /// <summary>Opens the main menu and starts free play by tapping, as on a phone.</summary>
    protected async Task OpenGameByTapAsync()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-free-play").TapAsync();
        await WaitForStateAsync(s => s.GameState == "Playing");
    }

    /// <summary>Starts free play and taps empty ground, which reveals the touch controls.</summary>
    protected async Task<EngineState> OpenGameWithTouchControlsAsync()
    {
        await OpenGameByTapAsync();
        await Page.Touchscreen.TapAsync(Viewport.Width / 2f, Viewport.Height / 2f);
        var state = await WaitForStateAsync(s => s.TouchControlsVisible);
        await Assertions.Expect(Page.GetByTestId("touch-controls")).ToBeVisibleAsync();
        return state;
    }

    /// <summary>The center and radius of a touch control, in CSS pixels.</summary>
    protected async Task<(double X, double Y, double Radius)> ControlAsync(string id)
    {
        var box = await BoxOfAsync($"touch-{id}");
        return ((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2, (box.Right - box.Left) / 2);
    }

    /// <summary>Dispatches one touch pointer event on the game canvas.</summary>
    protected async Task PointerAsync(string type, int pointerId, double x, double y) =>
        await Page.EvaluateAsync(
            """
            ([type, pointerId, x, y]) => document.querySelector('[data-testid=game-canvas]').dispatchEvent(new PointerEvent(type, {
              pointerId, pointerType: 'touch', isPrimary: pointerId === 1, clientX: x, clientY: y, bubbles: true, cancelable: true,
            }))
            """,
            new object[] { type, pointerId, x, y });

    /// <summary>Puts a finger on the center of joystick <paramref name="id"/> and drags it by (dx, dy) radii; it stays down.</summary>
    protected async Task DragStickAsync(string id, int pointerId, double dx, double dy)
    {
        var (x, y, radius) = await ControlAsync(id);
        await PointerAsync("pointerdown", pointerId, x, y);
        await PointerAsync("pointermove", pointerId, x + (dx * radius / 2), y + (dy * radius / 2));
        await PointerAsync("pointermove", pointerId, x + (dx * radius), y + (dy * radius));
    }

    /// <summary>A quick touch on button <paramref name="id"/>.</summary>
    protected async Task TapControlAsync(string id)
    {
        var (x, y, _) = await ControlAsync(id);
        await Page.Touchscreen.TapAsync((float)x, (float)y);
    }
}

[TestClass]
public sealed class TouchTests : TouchTestBase
{
    [TestMethod]
    public async Task Tap_RevealsTheTouchControls()
    {
        await OpenGameByTapAsync();
        var before = await GetStateAsync();
        Assert.IsFalse(before.TouchControlsVisible, "Hidden until touch is used.");

        await Page.Touchscreen.TapAsync(422, 195);

        var state = await WaitForStateAsync(s => s.TouchControlsVisible);
        Assert.AreEqual("Touch", state.ActiveInputDevice);
        Assert.AreEqual("work", state.TouchMode);
        Assert.AreEqual("Playing", state.GameState, "The revealing tap presses nothing.");
        foreach (var id in new[] { "left-stick", "right-stick", "mode", "change-tool", "camera", "garage", "pause" })
        {
            await Assertions.Expect(Page.GetByTestId($"touch-{id}")).ToBeVisibleAsync();
        }

        await Assertions.Expect(Page.GetByTestId("help-panel")).ToBeHiddenAsync();
        await Assertions.Expect(Page.GetByTestId("garage-button")).ToBeHiddenAsync();
        await Assertions.Expect(Page.GetByTestId("touch-mode")).ToHaveTextAsync("Work");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Controls_AreTouchSized_AndLeaveTheHudFree()
    {
        await OpenGameWithTouchControlsAsync();
        var hud = await BoxOfAsync("hud");

        foreach (var id in new[] { "left-stick", "right-stick", "mode", "change-tool", "camera", "garage", "pause" })
        {
            var box = await BoxOfAsync($"touch-{id}");
            Assert.IsGreaterThanOrEqualTo(44.0, box.Right - box.Left, $"{id}: {box}");
            Assert.IsGreaterThanOrEqualTo(44.0, box.Bottom - box.Top, $"{id}: {box}");
            Assert.IsTrue(box.Left >= 0 && box.Top >= 0 && box.Right <= Viewport.Width && box.Bottom <= Viewport.Height, $"{id} is cut off: {box}");
            Assert.IsFalse(box.Intersects(hud), $"{id} {box} covers the HUD {hud}.");
        }

        Assert.AreEqual("none", await Page.GetByTestId("game-canvas").EvaluateAsync<string>("c => getComputedStyle(c).touchAction"));
        Assert.AreEqual("none", await Page.GetByTestId("touch-controls").EvaluateAsync<string>("c => getComputedStyle(c).touchAction"));
    }

    [TestMethod]
    public async Task LeftStickDrag_ChangesTheSwingAngle()
    {
        var start = await OpenGameWithTouchControlsAsync();

        await DragStickAsync("left-stick", 1, -1, 0); // ←: swing left

        var state = await WaitForStateAsync(s => s.Excavator!.Joints.Swing > start.Excavator!.Joints.Swing + 0.1f);
        Assert.AreEqual(0f, state.Excavator!.Speed, "Work mode does not drive.");
        await Assertions.Expect(Page.GetByTestId("touch-left-stick")).ToHaveAttributeAsync("data-active", "true");
        var knob = await BoxOfAsync("touch-left-stick-knob");
        var (x, _, _) = await ControlAsync("left-stick");
        Assert.IsLessThan(x - 20, (knob.Left + knob.Right) / 2, "The knob follows the finger.");

        await PointerAsync("pointerup", 1, 0, 0);
        await Assertions.Expect(Page.GetByTestId("touch-left-stick")).ToHaveAttributeAsync("data-active", "false");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task DriveMode_SameDragMovesTheMachine()
    {
        var start = await OpenGameWithTouchControlsAsync();

        await TapControlAsync("mode");
        await WaitForStateAsync(s => s.TouchMode == "drive");
        await Assertions.Expect(Page.GetByTestId("touch-mode")).ToHaveTextAsync("Drive");
        await DragStickAsync("left-stick", 1, 0, -1); // ↑: forward

        var state = await WaitForStateAsync(s => s.Excavator!.Speed > 0.5f);
        Assert.IsGreaterThan(start.Excavator!.Position.X, state.Excavator!.Position.X, "Spawned facing +X.");
        Assert.AreEqual(start.Excavator.Joints.Swing, state.Excavator.Joints.Swing, "Drive mode does not swing.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task TwoSimultaneousDrags_MoveSwingAndBoom()
    {
        var start = await OpenGameWithTouchControlsAsync();

        await DragStickAsync("left-stick", 1, -1, 0); // swing left
        await DragStickAsync("right-stick", 2, 0, -1); // ↑: lower the boom

        var state = await WaitForStateAsync(s =>
            s.Excavator!.Joints.Swing > start.Excavator!.Joints.Swing + 0.1f && s.Excavator.Joints.Boom < start.Excavator.Joints.Boom - 0.05f);
        Assert.AreEqual("Playing", state.GameState);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task PauseButton_AndMenus_WorkByTapping()
    {
        await OpenGameWithTouchControlsAsync();

        await TapControlAsync("pause");

        await WaitForStateAsync(s => s.GameState == "Paused" && !s.TouchControlsVisible);
        await Assertions.Expect(Page.GetByTestId("touch-controls")).ToBeHiddenAsync();
        await Page.GetByTestId("item-pause-settings").TapAsync();
        await Page.GetByTestId("item-settings-back").TapAsync();
        await Page.GetByTestId("item-pause-resume").TapAsync();

        await WaitForStateAsync(s => s.GameState == "Playing" && s.TouchControlsVisible);
        await TapControlAsync("garage");
        await WaitForStateAsync(s => s.MenuOpen);
        await Page.GetByTestId("item-garage-back").TapAsync();
        await WaitForStateAsync(s => !s.MenuOpen && s.TouchControlsVisible);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Keyboard_HidesTheTouchControls()
    {
        await OpenGameWithTouchControlsAsync();

        await Page.Keyboard.PressAsync("KeyC");

        await WaitForStateAsync(s => s.ActiveInputDevice == "Keyboard" && !s.TouchControlsVisible);
        await Assertions.Expect(Page.GetByTestId("touch-controls")).ToBeHiddenAsync();
        await Assertions.Expect(Page.GetByTestId("help-panel")).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByTestId("garage-button")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task PixelRatio_IsCappedAtTwo()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.PixelRatio == 2);

        Assert.AreEqual(3.0, await Page.EvaluateAsync<double>("() => window.devicePixelRatio"));
        Assert.AreEqual(Viewport.Width * 2, state.Width, "The drawing buffer uses the capped ratio.");
        Assert.AreEqual(Viewport.Height * 2, state.Height);
    }

    [TestMethod]
    public async Task Portrait_ShowsTheRotateHint_AndPauses()
    {
        await OpenGameWithTouchControlsAsync();

        await Page.SetViewportSizeAsync(390, 844);

        var state = await WaitForStateAsync(s => s.GameState == "Paused" && s.Screens.Contains("rotate"));
        Assert.IsFalse(state.TouchControlsVisible);
        await Assertions.Expect(Page.GetByTestId("screen-rotate")).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByTestId("screen-rotate").Locator("h1")).ToHaveTextAsync("Please rotate your device");

        await Page.SetViewportSizeAsync(844, 390);

        await WaitForStateAsync(s => !s.Screens.Contains("rotate"));
        await Assertions.Expect(Page.GetByTestId("screen-pause")).ToBeVisibleAsync();
        Assert.AreEqual("Paused", (await GetStateAsync()).GameState, "Play resumes only when the player taps Resume.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}

/// <summary>A phone held upright from the start: the main menu waits under the rotate hint.</summary>
[TestClass]
public sealed class PortraitTouchTests : TouchTestBase
{
    protected override ViewportSize Viewport => new() { Width = 390, Height = 844 };

    [TestMethod]
    public async Task UprightPhone_ShowsTheRotateHintOverTheMainMenu()
    {
        await OpenMainMenuAsync();

        await Assertions.Expect(Page.GetByTestId("screen-rotate")).ToBeVisibleAsync();
        var state = await GetStateAsync();
        CollectionAssert.AreEqual(new[] { "main-menu", "rotate" }, state.Screens.ToArray());
        Assert.AreEqual("MainMenu", state.GameState);

        await Page.SetViewportSizeAsync(844, 390);

        await Page.GetByTestId("item-main-menu-free-play").TapAsync();
        await WaitForStateAsync(s => s.GameState == "Playing");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
