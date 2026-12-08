using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// Playwright cannot attach real gamepads, so an init script replaces <c>navigator.getGamepads</c> with a scripted
/// pad (standard mapping) that the tests move through <c>window.__testPad</c>.
/// </summary>
[TestClass]
public sealed class GamepadTests : BrowserTest
{
    private const string ScriptedPad = """
        (() => {
          const pad = {
            connected: false,
            axes: [0, 0, 0, 0],
            buttons: Array.from({ length: 17 }, () => 0),
          };
          window.__testPad = {
            connect() { pad.connected = true; },
            disconnect() { pad.connected = false; },
            setAxes(axes) { pad.axes = [...axes]; },
            setButton(index, value) { pad.buttons[index] = value; },
          };
          const read = () => ({
            id: 'Scripted pad (STANDARD GAMEPAD)',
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
    private const int A = 0;
    private const int RightTrigger = 7;
    private const int Start = 9;

    [TestInitialize]
    public async Task AddScriptedPadAsync() => await Page.AddInitScriptAsync(ScriptedPad);

    private async Task ConnectAsync() => await Page.EvaluateAsync("() => window.__testPad.connect()");

    private async Task DisconnectAsync() => await Page.EvaluateAsync("() => window.__testPad.disconnect()");

    private async Task SetAxesAsync(double leftX, double leftY, double rightX = 0, double rightY = 0) => await Page.EvaluateAsync("axes => window.__testPad.setAxes(axes)", new[] { leftX, leftY, rightX, rightY });

    private async Task SetButtonAsync(int index, double value) => await Page.EvaluateAsync("([index, value]) => window.__testPad.setButton(index, value)", new object[] { index, value });

    private async Task<EngineState> OpenGameWithPadAsync()
    {
        await OpenGameAsync();
        await ConnectAsync();
        return await WaitForStateAsync(s => s.GamepadConnected);
    }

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
