using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class TouchShellTests
{
    private const double StepSeconds = 1.0 / 60;
    private const double StepMs = 1000.0 / 60;
    private static readonly Viewport Phone = new(844, 390, 3, TouchScreen: true);
    private static readonly Viewport UprightPhone = new(390, 844, 3, TouchScreen: true);

    private readonly FakeGraphicsDevice _graphics = new();
    private double _timeMs;
    private int _nextPointer = 1;

    private (GameShell Shell, GameScene Scene) CreateShell(PlayerSettings? settings = null)
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, _graphics, new FixedTimestep(StepSeconds, maxFrameSeconds: 1), settings, scene: scene);
        shell.Start();
        shell.OnViewportChanged(Phone);
        return (shell, scene);
    }

    private (GameShell Shell, GameScene Scene) CreatePlayingShell()
    {
        var (shell, scene) = CreateShell();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Frames(shell);
        return (shell, scene);
    }

    // Plays with the touch controls shown: a first tap on empty ground reveals them.
    private (GameShell Shell, GameScene Scene) CreateTouchShell()
    {
        var (shell, scene) = CreatePlayingShell();
        Tap(shell, new(422, 195));
        Assert.IsTrue(shell.TouchControlsVisible);
        return (shell, scene);
    }

    private void Frames(GameShell shell, int count = 1, params PointerInput[] pointers)
    {
        for (var i = 0; i < count; i++)
        {
            shell.OnFrame(_timeMs, GamepadState.Disconnected, i == 0 ? pointers : []);
            _timeMs += StepMs;
        }
    }

    private static PointerInput Touch(int id, PointerPhase phase, Vector2 at) => new(id, phase, at.X, at.Y, PointerKind.Touch);

    private void Tap(GameShell shell, Vector2 at)
    {
        var id = _nextPointer++;
        Frames(shell, 1, Touch(id, PointerPhase.Down, at), Touch(id, PointerPhase.Up, at));
    }

    private static Vector2 CenterOf(GameShell shell, TouchControlId id) => shell.Touch.Layout[id].Center;

    // Holds a finger on a joystick, deflected by (dx, dy) radii, and returns its pointer id.
    private int Hold(GameShell shell, TouchControlId stick, float dx, float dy)
    {
        var id = _nextPointer++;
        var bounds = shell.Touch.Layout[stick];
        Frames(shell, 1, Touch(id, PointerPhase.Down, bounds.Center), Touch(id, PointerPhase.Move, bounds.Center + (new Vector2(dx, dy) * bounds.Radius)));
        return id;
    }

    [TestMethod]
    public void Shell_StartsWithoutTouchControls()
    {
        var (shell, _) = CreatePlayingShell();

        Assert.IsFalse(shell.TouchControlsVisible);
        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
        Assert.IsTrue(shell.KeyHelpVisible);
    }

    [TestMethod]
    public void Tap_RevealsTheTouchControls_AndHidesTheKeyHelp()
    {
        var (shell, _) = CreatePlayingShell();

        Tap(shell, CenterOf(shell, TouchControlId.Pause));

        Assert.AreEqual(InputDevice.Touch, shell.ActiveDevice);
        Assert.IsTrue(shell.TouchControlsVisible);
        Assert.IsFalse(shell.KeyHelpVisible, "The panel would cover the right joystick.");
        Assert.AreEqual(GameState.Playing, shell.States.Current, "The revealing tap presses nothing.");
        Assert.IsTrue(shell.Snapshot().TouchControlsVisible);
    }

    [TestMethod]
    public void MousePointer_DoesNotRevealTheTouchControls()
    {
        var (shell, _) = CreatePlayingShell();

        Frames(shell, 1, new PointerInput(1, PointerPhase.Down, 100, 100, PointerKind.Mouse));

        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
        Assert.IsFalse(shell.TouchControlsVisible);
    }

    [TestMethod]
    public void TapInAMenu_MakesTouchActive_ButShowsControlsOnlyWhilePlaying()
    {
        var (shell, _) = CreateShell();

        Tap(shell, new(422, 195));

        Assert.AreEqual(InputDevice.Touch, shell.ActiveDevice);
        Assert.IsFalse(shell.TouchControlsVisible, "The main menu is open.");

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Frames(shell);

        Assert.IsTrue(shell.TouchControlsVisible);
    }

    [TestMethod]
    public void LeftStick_SwingsTheHouse()
    {
        var (shell, scene) = CreateTouchShell();

        Hold(shell, TouchControlId.LeftStick, -1, 0);
        Frames(shell, 30);

        Assert.IsGreaterThan(0f, scene.Excavator.Joints.Swing, "← swings left (positive).");
        Assert.AreEqual(0f, scene.Excavator.Drive.Speed);
    }

    [TestMethod]
    public void LeftStick_InDriveMode_DrivesForward()
    {
        var (shell, scene) = CreateTouchShell();

        Tap(shell, CenterOf(shell, TouchControlId.Mode));
        Hold(shell, TouchControlId.LeftStick, 0, -1);
        Frames(shell, 30);

        Assert.AreEqual(TouchMode.Drive, shell.Snapshot().TouchMode);
        Assert.IsGreaterThan(0f, scene.Excavator.Drive.Speed);
        Assert.IsGreaterThan(0f, scene.Excavator.Pose.Position.X, "Spawned facing +X.");
        Assert.AreEqual(0f, scene.Excavator.Joints.Swing);
    }

    [TestMethod]
    public void BothSticks_WorkAtTheSameTime()
    {
        var (shell, scene) = CreateTouchShell();
        var boom = scene.Excavator.Joints.Boom;

        Hold(shell, TouchControlId.LeftStick, -1, 0);
        Hold(shell, TouchControlId.RightStick, 0, -1);
        Frames(shell, 30);

        Assert.IsGreaterThan(0f, scene.Excavator.Joints.Swing);
        Assert.IsLessThan(boom, scene.Excavator.Joints.Boom, "↑ lowers the boom.");
    }

    [TestMethod]
    public void ReleasingTheStick_StopsTheSwing()
    {
        var (shell, scene) = CreateTouchShell();
        var id = Hold(shell, TouchControlId.LeftStick, -1, 0);
        Frames(shell, 10);

        Frames(shell, 1, Touch(id, PointerPhase.Up, CenterOf(shell, TouchControlId.LeftStick)));
        var swing = scene.Excavator.Joints.Swing;
        Frames(shell, 30);

        Assert.AreEqual(swing, scene.Excavator.Joints.Swing, 0.05f, "The swing slows to a stop.");
        Assert.AreEqual(0, shell.Touch.BoundPointers);
    }

    [TestMethod]
    public void PauseButton_Pauses_AndHidesTheControls()
    {
        var (shell, _) = CreateTouchShell();
        Hold(shell, TouchControlId.LeftStick, -1, 0);

        Tap(shell, CenterOf(shell, TouchControlId.Pause));

        Assert.AreEqual(GameState.Paused, shell.States.Current);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
        Assert.IsFalse(shell.TouchControlsVisible);
        Assert.AreEqual(0, shell.Touch.BoundPointers, "Hidden controls hold no touch.");
    }

    [TestMethod]
    public void GarageButton_OpensTheGarage()
    {
        var (shell, _) = CreateTouchShell();

        Tap(shell, CenterOf(shell, TouchControlId.Garage));

        Assert.IsTrue(shell.IsGarageOpen);
        Assert.IsFalse(shell.TouchControlsVisible);
    }

    [TestMethod]
    public void ChangeToolButton_ChangesTheTool()
    {
        var (shell, scene) = CreateTouchShell();
        var tool = scene.Excavator.Definition.Tool.Id;

        Tap(shell, CenterOf(shell, TouchControlId.ChangeTool));

        Assert.AreNotEqual(tool, scene.Excavator.Definition.Tool.Id);
    }

    [TestMethod]
    public void CameraButton_SwitchesTheCamera()
    {
        var (shell, scene) = CreateTouchShell();
        var camera = scene.CameraMode;

        Tap(shell, CenterOf(shell, TouchControlId.Camera));

        Assert.AreNotEqual(camera, scene.CameraMode);
    }

    [TestMethod]
    public void Key_HidesTheTouchControls_AndReleasesTheirTouches()
    {
        var (shell, scene) = CreateTouchShell();
        Hold(shell, TouchControlId.LeftStick, -1, 0);

        shell.OnKey("KeyW", isDown: true);
        shell.OnKey("KeyW", isDown: false);
        Frames(shell);
        var swing = scene.Excavator.Joints.Swing;
        Frames(shell, 30);

        Assert.AreEqual(InputDevice.Keyboard, shell.ActiveDevice);
        Assert.IsFalse(shell.TouchControlsVisible);
        Assert.IsTrue(shell.KeyHelpVisible);
        Assert.AreEqual(0, shell.Touch.BoundPointers);
        Assert.AreEqual(swing, scene.Excavator.Joints.Swing, 0.05f);
    }

    [TestMethod]
    public void Gamepad_HidesTheTouchControls()
    {
        var (shell, _) = CreateTouchShell();

        shell.OnFrame(_timeMs, GamepadState.Create(leftStick: new(0.8f, 0)));

        Assert.AreEqual(InputDevice.Gamepad, shell.ActiveDevice);
        Assert.IsFalse(shell.TouchControlsVisible);
    }

    [TestMethod]
    public void CornerGarageButton_IsHidden_WhileTheTouchControlsShowTheirOwn()
    {
        var (shell, _) = CreatePlayingShell();
        Assert.IsTrue(shell.TryTakePageUpdate(out var before));
        Assert.IsTrue(before.ShowGarageButton);

        Tap(shell, new(422, 195));

        Assert.IsTrue(shell.TryTakePageUpdate(out var after));
        Assert.IsFalse(after.ShowGarageButton);
    }

    [TestMethod]
    public void FocusLost_ReleasesTheTouches_AndPauses()
    {
        var (shell, _) = CreateTouchShell();
        Hold(shell, TouchControlId.LeftStick, -1, 0);

        shell.OnFocusLost();

        Assert.AreEqual(0, shell.Touch.BoundPointers);
        Assert.AreEqual(GameState.Paused, shell.States.Current);
    }

    [TestMethod]
    public void TouchUpdate_ReportsVisibilityKnobsAndHeldControls_OnlyWhenChanged()
    {
        var (shell, _) = CreatePlayingShell();
        Assert.IsFalse(shell.TryTakeTouchUpdate(out _), "Hidden from the start.");

        Tap(shell, new(422, 195));
        Assert.IsTrue(shell.TryTakeTouchUpdate(out var shown));
        Assert.AreEqual(new TouchView(true, 0, 0, 0, 0, 0), shown);
        Assert.IsFalse(shell.TryTakeTouchUpdate(out _));

        Hold(shell, TouchControlId.LeftStick, -1, 0);
        Assert.IsTrue(shell.TryTakeTouchUpdate(out var held));
        Assert.AreEqual(-1f, held.LeftX, 1e-5f);
        Assert.AreEqual(1 << (int)TouchControlId.LeftStick, held.ActiveControls);
    }

    [TestMethod]
    public void TouchLayoutUpdate_FollowsTheViewportTheModeAndTheLanguage()
    {
        var settings = new PlayerSettings("en", UnitSystem.Metric);
        var (shell, _) = CreateShell(settings);
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Tap(shell, new(422, 195));

        Assert.IsTrue(shell.TryTakeTouchLayoutUpdate(out var first));
        Assert.IsFalse(shell.TryTakeTouchLayoutUpdate(out _));
        var layout = TouchJson.Deserialize(first);
        Assert.AreEqual("work", layout.Mode);
        Assert.AreEqual(844f, layout.Controls.Max(control => control.X + control.Width) + TouchLayout.CornerMargin, 1e-3f);

        Tap(shell, CenterOf(shell, TouchControlId.Mode));
        Assert.IsTrue(shell.TryTakeTouchLayoutUpdate(out var drive));
        Assert.AreEqual("drive", TouchJson.Deserialize(drive).Mode);

        settings.Language = "de";
        Assert.IsTrue(shell.TryTakeTouchLayoutUpdate(out var german));
        Assert.AreEqual("Fahren", TouchJson.Deserialize(german).Controls.Single(control => control.Id == "mode").Label);

        shell.OnViewportChanged(new Viewport(1024, 768, 2, TouchScreen: true));
        Assert.IsTrue(shell.TryTakeTouchLayoutUpdate(out var tablet));
        Assert.AreEqual(1024f, TouchJson.Deserialize(tablet).Controls.Max(control => control.X + control.Width) + TouchLayout.CornerMargin, 1e-3f);
    }

    [TestMethod]
    public void ViewportOfTheSameSize_KeepsTheTouches()
    {
        var (shell, _) = CreateTouchShell();
        Hold(shell, TouchControlId.LeftStick, -1, 0);
        var layout = shell.Touch.Layout;

        shell.OnViewportChanged(Phone with { DevicePixelRatio = 2 });

        Assert.AreSame(layout, shell.Touch.Layout);
        Assert.AreEqual(1, shell.Touch.BoundPointers);
    }

    [TestMethod]
    public void ViewportWithoutASize_KeepsTheLayout()
    {
        var (shell, _) = CreateShell();
        var layout = shell.Touch.Layout;

        shell.OnViewportChanged(new Viewport(0, 0, 1, TouchScreen: false));
        shell.OnViewportChanged(new Viewport(float.NaN, 390, 1, TouchScreen: false));

        Assert.AreSame(layout, shell.Touch.Layout);
    }

    [TestMethod]
    public void Viewport_CapsThePixelRatio()
    {
        var (shell, _) = CreateShell();

        Assert.AreEqual(2.0, _graphics.PixelRatio, "A phone's ratio of 3 is capped at 2.");
        Assert.AreEqual(2.0, shell.Snapshot().PixelRatio);

        shell.OnViewportChanged(Phone with { DevicePixelRatio = 1.25 });

        Assert.AreEqual(1.25, shell.Snapshot().PixelRatio);
        Assert.AreEqual(Phone with { DevicePixelRatio = 1.25 }, shell.Viewport);
    }

    [TestMethod]
    public void UprightPhone_WhilePlaying_PausesUnderTheRotateHint()
    {
        var (shell, _) = CreatePlayingShell();

        shell.OnViewportChanged(UprightPhone);

        Assert.AreEqual(GameState.Paused, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.PauseScreenId, GameShell.RotateScreenId }, shell.Snapshot().Screens.ToArray());
        Assert.IsTrue(shell.IsRotateHintShown);
        Assert.IsFalse(shell.HudVisible);
    }

    [TestMethod]
    public void TurningItSideways_ClosesTheHint_AndStaysPaused()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnViewportChanged(UprightPhone);

        shell.OnViewportChanged(Phone);

        Assert.IsFalse(shell.IsRotateHintShown);
        Assert.AreEqual(GameState.Paused, shell.States.Current);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
    }

    [TestMethod]
    public void UprightPhone_InTheMainMenu_ShowsTheHintOverIt()
    {
        var (shell, _) = CreateShell();

        shell.OnViewportChanged(UprightPhone);
        shell.OnViewportChanged(UprightPhone with { Height = 800 });

        Assert.AreEqual(GameState.MainMenu, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.MainMenuScreenId, GameShell.RotateScreenId }, shell.Snapshot().Screens.ToArray(), "Shown once.");
    }

    [TestMethod]
    public void RotateHint_CannotBeDismissed()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnViewportChanged(UprightPhone);

        shell.OnKey("Escape", isDown: true);
        shell.OnKey("Escape", isDown: false);
        shell.OnFrame(_timeMs, GamepadState.WithButtons(GamepadButton.B));

        Assert.AreEqual(GameShell.RotateScreenId, shell.Screens.Top?.Id);
    }

    [TestMethod]
    public void NarrowDesktopWindow_GetsNoRotateHint()
    {
        var (shell, _) = CreatePlayingShell();

        shell.OnViewportChanged(new Viewport(400, 800, 1, TouchScreen: false));

        Assert.IsFalse(shell.IsRotateHintShown);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void UprightPhone_BeforeStart_ShowsTheHintOverTheMainMenu()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, _graphics, scene: scene);

        shell.OnViewportChanged(UprightPhone);
        Assert.AreEqual(0, shell.Screens.Count, "Nothing before the main menu.");
        shell.Start();

        Assert.AreEqual(GameShell.RotateScreenId, shell.Screens.Top?.Id);
    }

    [TestMethod]
    public void RotateHint_IsTranslated()
    {
        var settings = new PlayerSettings("en", UnitSystem.Metric);
        var (shell, _) = CreateShell(settings);
        shell.OnViewportChanged(UprightPhone);

        settings.Language = "de";

        var top = shell.Screens.Top!;
        Assert.AreEqual(Translations.For("de")[TextKeys.RotateTitle], top.Title);
        Assert.AreEqual(Translations.For("de")[TextKeys.RotateText], ((NoteItem)top.Items[0]).Label);
    }
}

[TestClass]
public sealed class TouchLayoutViewTests
{
    [TestMethod]
    public void Create_LabelsEveryControl_ForTheMode()
    {
        var text = Translations.For("en");
        var layout = TouchLayout.Create(844, 390);

        var work = TouchLayoutView.Create(layout, TouchMode.Work, text);
        var drive = TouchLayoutView.Create(layout, TouchMode.Drive, text);

        CollectionAssert.AreEqual(
            new[] { "left-stick", "right-stick", "mode", "change-tool", "camera", "garage", "pause" },
            work.Controls.Select(control => control.Id).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Swing · Stick", "Boom · Tool", "Work", "Tool", "Camera", "Garage", "Pause" },
            work.Controls.Select(control => control.Label).ToArray());
        Assert.AreEqual("Drive · Steer", drive.Controls[0].Label);
        Assert.AreEqual("Drive", drive.Controls[2].Label);
        Assert.IsTrue(work.Controls[0].Joystick);
        Assert.IsFalse(work.Controls[6].Joystick);
        Assert.AreEqual(1 << 6, work.Controls[6].Bit);
    }

    [TestMethod]
    public void Json_RoundTrips()
    {
        var view = TouchLayoutView.Create(TouchLayout.Create(640, 360), TouchMode.Drive, Translations.For("de"));

        var copy = TouchJson.Deserialize(TouchJson.Serialize(view));

        Assert.AreEqual(view.Mode, copy.Mode);
        CollectionAssert.AreEqual(view.Controls.ToArray(), copy.Controls.ToArray());
        StringAssert.StartsWith(TouchJson.Serialize(view), """{"mode":"drive","controls":[{"id":"left-stick","joystick":true,""");
    }

    [TestMethod]
    public void TouchView_OfHiddenControls_IsEmpty()
    {
        var controls = new TouchControls(TouchLayout.Create(844, 390));
        var center = controls.Layout[TouchControlId.LeftStick].Center;
        controls.Handle(new PointerInput(1, PointerPhase.Down, center.X - 50, center.Y, PointerKind.Touch));

        Assert.AreEqual(default, TouchView.Of(controls, visible: false));
        Assert.IsLessThan(0f, TouchView.Of(controls, visible: true).LeftX);
    }
}
