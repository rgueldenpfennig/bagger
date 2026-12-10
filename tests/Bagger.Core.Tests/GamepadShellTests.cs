using Bagger.Core.Excavators;
using Bagger.Core.Hud;
using Bagger.Core.Input;
using Bagger.Core.States;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GamepadShellTests
{
    private const double StepSeconds = 1.0 / 60;
    private const double StepMs = 1000.0 / 60;

    private double _timeMs;

    private static (GameShell Shell, GameScene Scene) CreateShell(GamepadMap? gamepadMap = null)
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepSeconds, maxFrameSeconds: 1), scene: scene, gamepadMap: gamepadMap);
        shell.Start();
        return (shell, scene);
    }

    private (GameShell Shell, GameScene Scene) CreatePlayingShell(GamepadMap? gamepadMap = null)
    {
        var (shell, scene) = CreateShell(gamepadMap);
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Frames(shell, GamepadState.Idle, 1);
        return (shell, scene);
    }

    // Each frame advances exactly one simulation step.
    private void Frames(GameShell shell, GamepadState pad, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            shell.OnFrame(_timeMs, pad);
            _timeMs += StepMs;
        }
    }

    // A press: the button goes down for one frame, then up.
    private void Tap(GameShell shell, GamepadButton button)
    {
        Frames(shell, GamepadState.WithButtons(button));
        Frames(shell, GamepadState.Idle);
    }

    [TestMethod]
    public void LeftStick_WhilePlaying_SwingsTheHouse()
    {
        var (shell, scene) = CreatePlayingShell();

        Frames(shell, GamepadState.Create(leftStick: new(-1, 0)), 30);

        Assert.IsGreaterThan(0f, scene.Excavator.Joints.Swing, "← swings left (positive).");
    }

    [TestMethod]
    public void RightStick_WhilePlaying_LowersTheBoom()
    {
        var (shell, scene) = CreatePlayingShell();
        var before = scene.Excavator.Joints.Boom;

        Frames(shell, GamepadState.Create(rightStick: new(0, -1)), 30);

        Assert.IsLessThan(before, scene.Excavator.Joints.Boom);
    }

    [TestMethod]
    public void RightTrigger_DrivesForward()
    {
        var (shell, scene) = CreatePlayingShell();

        Frames(shell, GamepadState.WithButtons(GamepadButton.RightTrigger), 30);

        Assert.IsGreaterThan(0f, scene.Excavator.Drive.Speed);
        Assert.IsGreaterThan(0f, scene.Excavator.Pose.Position.X, "Spawned facing +X.");
    }

    [TestMethod]
    public void HalfStickDeflection_GivesAboutHalfTheJointSpeed()
    {
        var (full, fullScene) = CreatePlayingShell();
        var (half, halfScene) = CreatePlayingShell();

        // Long enough to reach the target speed, short enough to stay off the swing limits.
        Frames(full, GamepadState.Create(leftStick: new(-1, 0)), 20);
        Frames(half, GamepadState.Create(leftStick: new(-0.575f, 0)), 20);

        var ratio = halfScene.Excavator.JointSpeeds.Swing / fullScene.Excavator.JointSpeeds.Swing;
        Assert.AreEqual(0.5f, ratio, 0.02f);
    }

    [TestMethod]
    public void HalfTrigger_GivesAboutHalfTheDriveSpeed()
    {
        var (full, fullScene) = CreatePlayingShell();
        var (half, halfScene) = CreatePlayingShell();

        Frames(full, GamepadState.WithButtons(GamepadButton.RightTrigger), 180);
        Frames(half, GamepadState.Create(buttonValues: [(GamepadButton.RightTrigger, 0.525f)]), 180);

        Assert.AreEqual(0.5f, halfScene.Excavator.Drive.Speed / fullScene.Excavator.Drive.Speed, 0.02f);
    }

    [TestMethod]
    public void KeyboardAndGamepad_LargerAbsoluteValueWins()
    {
        var (shell, scene) = CreatePlayingShell();
        var pad = GamepadState.Create(leftStick: new(0.575f, 0)); // half swing right

        shell.OnKey("KeyQ", isDown: true); // full swing left
        Frames(shell, pad, 20);

        Assert.IsGreaterThan(0f, scene.Excavator.JointSpeeds.Swing, "The key's full deflection wins.");
        shell.OnKey("KeyQ", isDown: false);
        Frames(shell, pad, 40);
        Assert.IsLessThan(0f, scene.Excavator.JointSpeeds.Swing, "Without the key, the stick drives.");
    }

    [TestMethod]
    public void Start_OpensPause_AndAOnResumeContinues()
    {
        var (shell, _) = CreatePlayingShell();

        Tap(shell, GamepadButton.Start);

        Assert.AreEqual(GameState.Paused, shell.States.Current);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
        Assert.AreEqual(GameShell.ResumeItemId, shell.Snapshot().FocusedItem);

        Tap(shell, GamepadButton.A);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count);
    }

    [TestMethod]
    public void B_OnPause_Resumes()
    {
        var (shell, _) = CreatePlayingShell();
        Tap(shell, GamepadButton.Start);

        Tap(shell, GamepadButton.B);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void AAndBTogether_OnPause_ResumeOnce()
    {
        var (shell, _) = CreatePlayingShell();
        Tap(shell, GamepadButton.Start);

        Frames(shell, GamepadState.WithButtons(GamepadButton.A, GamepadButton.B));

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count, "B does not reach a screen once A closed the last one.");
    }

    [TestMethod]
    public void DPad_MovesTheFocusOnThePauseScreen()
    {
        var (shell, _) = CreatePlayingShell();
        Tap(shell, GamepadButton.Start);

        Tap(shell, GamepadButton.DPadDown);

        Assert.AreEqual(GameShell.LevelsItemId, shell.Snapshot().FocusedItem);
    }

    [TestMethod]
    public void HeldStick_RepeatsFocusMovesAfterTheDelay()
    {
        var (shell, _) = CreatePlayingShell();
        Tap(shell, GamepadButton.Start);
        var down = GamepadState.Create(leftStick: new(0, 1));

        Frames(shell, down);
        Assert.AreEqual(GameShell.LevelsItemId, shell.Snapshot().FocusedItem);
        Frames(shell, down, 20); // ~333 ms: still within the repeat delay
        Assert.AreEqual(GameShell.LevelsItemId, shell.Snapshot().FocusedItem);
        Frames(shell, down, 6); // past 400 ms
        Assert.AreEqual(GameShell.SettingsItemId, shell.Snapshot().FocusedItem);
    }

    [TestMethod]
    public void MainMenu_AOnFreePlay_StartsPlaying()
    {
        var (shell, _) = CreateShell();
        Frames(shell, GamepadState.Idle);

        Tap(shell, GamepadButton.A);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void Back_OpensTheGarage_WhichTheGamepadCanUseAndClose()
    {
        var (shell, scene) = CreatePlayingShell();

        Tap(shell, GamepadButton.Back);
        Assert.IsTrue(shell.IsGarageOpen);
        Assert.AreEqual(GameShell.UndercarriageItemId, shell.Snapshot().FocusedItem);

        Tap(shell, GamepadButton.DPadRight); // wheeled
        Tap(shell, GamepadButton.DPadDown); // tool
        Tap(shell, GamepadButton.DPadDown); // respawn
        Tap(shell, GamepadButton.A);

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.AreEqual("wheeled", scene.Selection.UndercarriageId);

        Tap(shell, GamepadButton.Back);
        Tap(shell, GamepadButton.Back);
        Assert.IsFalse(shell.IsGarageOpen, "Back closes the garage again.");
        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void OpenScreen_GamepadDoesNotReachTheGame()
    {
        var (shell, scene) = CreatePlayingShell();
        Tap(shell, GamepadButton.Back); // garage: the simulation keeps running under it
        var tick = shell.Loop.Tick;

        Frames(shell, GamepadState.Create(leftStick: new(-1, 0), rightStick: default, (GamepadButton.RightTrigger, 1f)), 30);

        Assert.IsGreaterThan(tick, shell.Loop.Tick);
        Assert.AreEqual(0f, scene.Excavator.Drive.Speed);
        Assert.AreEqual(0f, scene.Excavator.JointSpeeds.Swing);
    }

    [TestMethod]
    public void ButtonHeldWhileAScreenCloses_IsNotAPress()
    {
        var (shell, scene) = CreatePlayingShell();
        Tap(shell, GamepadButton.Start);
        var tool = scene.Excavator.Definition.Tool.Id;

        Frames(shell, GamepadState.WithButtons(GamepadButton.Y), 2); // held on the pause screen
        Frames(shell, GamepadState.WithButtons(GamepadButton.Y, GamepadButton.B)); // resume
        Frames(shell, GamepadState.WithButtons(GamepadButton.Y), 5);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(tool, scene.Excavator.Definition.Tool.Id);
    }

    [TestMethod]
    public void Y_ChangesTheToolAndX_TheCamera()
    {
        var (shell, scene) = CreatePlayingShell();
        var tool = scene.Excavator.Definition.Tool.Id;
        var camera = scene.CameraMode;

        Tap(shell, GamepadButton.Y);
        Tap(shell, GamepadButton.X);

        Assert.AreNotEqual(tool, scene.Excavator.Definition.Tool.Id);
        Assert.AreNotEqual(camera, scene.CameraMode);
    }

    [TestMethod]
    public void KeyHelpInput_TogglesTheHelpPanel()
    {
        var map = new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>> { [ControlAction.KeyHelp] = [GamepadInput.RightStickPress] });
        var (shell, _) = CreatePlayingShell(map);
        Assert.IsTrue(shell.KeyHelpVisible);

        Tap(shell, GamepadButton.RightStickPress);

        Assert.IsFalse(shell.KeyHelpVisible);
    }

    [TestMethod]
    public void ActiveDevice_IsTheLastDeviceThatProducedInput()
    {
        var (shell, _) = CreatePlayingShell();
        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
        Assert.AreEqual(InputDevice.Keyboard, shell.Snapshot().ActiveInputDevice);

        Frames(shell, GamepadState.Create(rightStick: new(0.5f, 0)));
        Assert.AreEqual(InputDevice.Gamepad, shell.Snapshot().ActiveInputDevice);

        shell.OnKey("KeyW", isDown: true);
        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);

        Frames(shell, GamepadState.Create(rightStick: new(0.5f, 0)), 5);
        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice, "A stick held still does not take over.");

        Frames(shell, GamepadState.WithButtons(GamepadButton.A));
        Assert.AreEqual(InputDevice.Gamepad, shell.ActiveDevice);
    }

    [TestMethod]
    public void ActiveDevice_ConnectedButUntouchedPad_DoesNotTakeOver()
    {
        var (shell, _) = CreatePlayingShell();

        Frames(shell, GamepadState.Create(leftStick: new(0.05f, -0.1f)), 10);

        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
    }

    [TestMethod]
    public void KeyHelp_ShowsTheActiveDevicesBindings()
    {
        var (shell, _) = CreatePlayingShell();
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var keyboard));
        Assert.AreEqual("T", ChangeToolKeys(keyboard));

        Frames(shell, GamepadState.WithButtons(GamepadButton.A));

        Assert.IsInstanceOfType<GamepadBindings>(shell.ActiveBindings);
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var gamepad));
        Assert.AreEqual("Y", ChangeToolKeys(gamepad));
        Assert.IsFalse(shell.TryTakeHudTextsUpdate(out _), "Unchanged.");

        shell.OnKey("KeyW", isDown: true);
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var back));
        Assert.AreEqual("T", ChangeToolKeys(back));
    }

    [TestMethod]
    public void IdentifyGamepad_SonyPad_KeyHelpNamesPlayStationButtons()
    {
        var (shell, _) = CreatePlayingShell();
        Frames(shell, GamepadState.WithButtons(GamepadButton.A));
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var xbox));
        Assert.AreEqual("Y", ChangeToolKeys(xbox));
        Assert.AreEqual(GamepadStyle.Standard, shell.Snapshot().GamepadStyle);

        shell.IdentifyGamepad("DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)");

        Assert.AreEqual(GamepadStyle.PlayStation, shell.Snapshot().GamepadStyle);
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var playStation));
        Assert.AreEqual("△", ChangeToolKeys(playStation));
        shell.IdentifyGamepad("DualSense Wireless Controller");
        Assert.IsFalse(shell.TryTakeHudTextsUpdate(out _), "The same style changes nothing.");

        shell.IdentifyGamepad(string.Empty);

        Assert.AreEqual(GamepadStyle.Standard, shell.GamepadStyle);
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var back));
        Assert.AreEqual("Y", ChangeToolKeys(back));
    }

    [TestMethod]
    public void IdentifyGamepad_WhileTheKeyboardIsActive_KeepsTheKeys()
    {
        var (shell, _) = CreatePlayingShell();
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out _));

        shell.IdentifyGamepad("DualSense Wireless Controller");

        Assert.IsFalse(shell.TryTakeHudTextsUpdate(out _), "The panel shows keys until the pad is used.");
        Frames(shell, GamepadState.WithButtons(GamepadButton.A));
        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var playStation));
        Assert.AreEqual("△", ChangeToolKeys(playStation));
    }

    [TestMethod]
    public void ConnectAndDisconnect_AreReported()
    {
        var (shell, _) = CreatePlayingShell();
        Frames(shell, GamepadState.Disconnected);
        Assert.IsFalse(shell.GamepadConnected);
        Assert.IsFalse(shell.Snapshot().GamepadConnected);

        Frames(shell, GamepadState.Idle);
        Assert.IsTrue(shell.Snapshot().GamepadConnected);
        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice, "Connecting alone is no input.");

        Frames(shell, GamepadState.Disconnected);
        Assert.IsFalse(shell.GamepadConnected);
    }

    [TestMethod]
    public void Disconnect_WhileDriving_StopsTheInputAndReturnsToTheKeyboard()
    {
        var (shell, scene) = CreatePlayingShell();
        Frames(shell, GamepadState.Create(leftStick: new(-1, 0), rightStick: default, (GamepadButton.RightTrigger, 1f)), 20);
        Assert.AreEqual(InputDevice.Gamepad, shell.ActiveDevice);

        Frames(shell, GamepadState.Disconnected, 120);

        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
        Assert.AreEqual(0f, scene.Excavator.Drive.Speed);
        Assert.AreEqual(0f, scene.Excavator.JointSpeeds.Swing);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void OnFrame_RejectsANullGamepad()
    {
        var (shell, _) = CreateShell();

        Assert.ThrowsExactly<ArgumentNullException>(() => shell.OnFrame(0, null!));
    }

    private static string ChangeToolKeys(string json) =>
        string.Join(",", HudJson.Deserialize(json).KeyHelp.Groups.SelectMany(group => group.Rows).Single(row => row.Id == "change-tool").Keys.SelectMany(keys => keys));
}
