using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// Playwright cannot attach real gamepads, so an init script replaces <c>navigator.getGamepads</c> with a scripted
/// pad (standard mapping) that the tests move through <c>window.__testPad</c>.
/// </summary>
public abstract class GamepadTestBase : HudTestBase
{
    private const string ScriptedPad = """
        (() => {
          const pad = {
            id: 'Scripted pad (STANDARD GAMEPAD)',
            connected: false,
            axes: [0, 0, 0, 0],
            buttons: Array.from({ length: 17 }, () => 0),
          };
          window.__testPad = {
            connect() { pad.connected = true; },
            disconnect() { pad.connected = false; },
            setAxes(axes) { pad.axes = [...axes]; },
            setButton(index, value) { pad.buttons[index] = value; },
            setId(id) { pad.id = id; },
          };
          const read = () => ({
            id: pad.id,
            index: 0,
            connected: true,
            mapping: 'standard',
            timestamp: performance.now(),
            axes: [...pad.axes],
            buttons: pad.buttons.map((value) => ({ value, pressed: value >= 0.5, touched: value > 0 })),
          });
          Object.defineProperty(Navigator.prototype, 'getGamepads', {
            configurable: true,
            value: () => [pad.connected ? read() : null, null, null, null],
          });
        })();
        """;

    // Standard mapping button indexes.
    protected const int A = 0;
    protected const int RightTrigger = 7;
    protected const int Start = 9;

    [TestInitialize]
    public async Task AddScriptedPadAsync() => await Page.AddInitScriptAsync(ScriptedPad);

    protected async Task ConnectAsync() => await Page.EvaluateAsync("() => window.__testPad.connect()");

    protected async Task DisconnectAsync() => await Page.EvaluateAsync("() => window.__testPad.disconnect()");

    protected async Task SetAxesAsync(double leftX, double leftY, double rightX = 0, double rightY = 0) => await Page.EvaluateAsync("axes => window.__testPad.setAxes(axes)", new[] { leftX, leftY, rightX, rightY });

    protected async Task SetButtonAsync(int index, double value) => await Page.EvaluateAsync("([index, value]) => window.__testPad.setButton(index, value)", new object[] { index, value });

    protected async Task SetIdAsync(string id) => await Page.EvaluateAsync("id => window.__testPad.setId(id)", id);

    protected async Task<EngineState> OpenGameWithPadAsync()
    {
        await OpenGameAsync();
        await ConnectAsync();
        return await WaitForStateAsync(s => s.GamepadConnected);
    }
}

[TestClass]
public sealed class GamepadTests : GamepadTestBase
{

    [TestMethod]
    public async Task LeftStick_ChangesTheSwingAngle()
    {
        var start = await OpenGameWithPadAsync();

        await SetAxesAsync(-1, 0); // ←: swing left

        var state = await WaitForStateAsync(s => s.Excavator!.Joints.Swing > start.Excavator!.Joints.Swing + 0.1f);
        Assert.AreEqual("Gamepad", state.ActiveInputDevice);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task RightTrigger_DrivesForward()
    {
        await OpenGameWithPadAsync();

        await SetButtonAsync(RightTrigger, 1);

        var state = await WaitForStateAsync(s => s.Excavator!.Speed > 0.5f);
        Assert.IsGreaterThan(0f, state.Excavator!.Position.X, "Spawned facing +X.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Start_OpensPause_AndAOnResumeContinues()
    {
        await OpenGameWithPadAsync();

        await SetButtonAsync(Start, 1);
        var paused = await WaitForStateAsync(s => s.GameState == "Paused");
        await SetButtonAsync(Start, 0);
        Assert.AreEqual("resume", paused.FocusedItem);
        await Assertions.Expect(Page.GetByTestId("screen-pause")).ToBeVisibleAsync();

        await SetButtonAsync(A, 1);
        await WaitForStateAsync(s => s.GameState == "Playing" && s.Screens.Count == 0);
        await SetButtonAsync(A, 0);

        await Assertions.Expect(Page.GetByTestId("screen-pause")).ToBeHiddenAsync();
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task ActiveInputDevice_SwitchesBetweenGamepadAndKeyboard()
    {
        var state = await OpenGameWithPadAsync();
        Assert.AreEqual("Keyboard", state.ActiveInputDevice, "Connecting alone is no input.");
        var changeTool = Page.GetByTestId("help-row-change-tool").Locator("kbd");
        await Assertions.Expect(changeTool).ToHaveTextAsync("T");

        await SetAxesAsync(0, 0, 0.8, 0);
        await WaitForStateAsync(s => s.ActiveInputDevice == "Gamepad");
        await Assertions.Expect(changeTool).ToHaveTextAsync("Y");

        await Page.Keyboard.PressAsync("KeyW");
        await WaitForStateAsync(s => s.ActiveInputDevice == "Keyboard");
        await Assertions.Expect(changeTool).ToHaveTextAsync("T");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task DualSense_KeyHelpNamesPlayStationButtons()
    {
        await OpenGameAsync();
        await SetIdAsync("DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)");
        await ConnectAsync();
        await WaitForStateAsync(s => s.GamepadConnected && s.GamepadStyle == "PlayStation");

        await SetAxesAsync(0, 0, 0.8, 0);
        await WaitForStateAsync(s => s.ActiveInputDevice == "Gamepad");

        await Assertions.Expect(Page.GetByTestId("help-row-camera").Locator("kbd")).ToHaveTextAsync("□");
        await Assertions.Expect(Page.GetByTestId("help-row-change-tool").Locator("kbd")).ToHaveTextAsync("△");
        await Assertions.Expect(Page.GetByTestId("help-row-pause").Locator("kbd")).ToHaveTextAsync("Options");

        await DisconnectAsync();
        await WaitForStateAsync(s => !s.GamepadConnected && s.GamepadStyle == "Standard");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task DisconnectingThePad_GivesNoErrors()
    {
        await OpenGameWithPadAsync();
        await SetAxesAsync(-1, 0);
        await SetButtonAsync(RightTrigger, 1);
        await WaitForStateAsync(s => s.ActiveInputDevice == "Gamepad" && s.Excavator!.Speed > 0.5f);

        await DisconnectAsync();

        var state = await WaitForStateAsync(s => !s.GamepadConnected && s.Excavator!.Speed == 0);
        Assert.AreEqual("Keyboard", state.ActiveInputDevice);
        Assert.AreEqual("Playing", state.GameState);

        await ConnectAsync();
        await WaitForStateAsync(s => s.GamepadConnected);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}

/// <summary>The gamepad's key help, in German (the longest labels), on a 640 × 360 landscape phone.</summary>
[TestClass]
public sealed class GamepadSmallViewportTests : GamepadTestBase
{
    protected override ViewportSize Viewport => new() { Width = 640, Height = 360 };

    protected override string Locale => "de-DE";

    [TestMethod]
    public async Task GamepadHelpPanel_FitsWithoutOverlappingTheHudOrTheGarageButton()
    {
        await OpenGameWithPadAsync();

        await SetAxesAsync(0, 0, 0.8, 0);
        await WaitForStateAsync(s => s.ActiveInputDevice == "Gamepad");
        await Assertions.Expect(Page.GetByTestId("help-row-swing").Locator("kbd").First).ToHaveTextAsync("Linker Stick ←");

        await AssertInLowerRightCornerAsync();
        var panel = await BoxOfAsync("help-panel");
        var hud = await BoxOfAsync("hud");
        var garage = await BoxOfAsync("garage-button");
        Assert.IsFalse(panel.Intersects(hud), $"Panel {panel} overlaps the HUD {hud}.");
        Assert.IsFalse(panel.Intersects(garage), $"Panel {panel} overlaps the garage button {garage}.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
