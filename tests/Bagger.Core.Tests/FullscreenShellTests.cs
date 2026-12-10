using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class FullscreenShellTests
{
    private const double StepSeconds = 1.0 / 60;
    private static readonly Viewport Phone = new(844, 390, 3, TouchScreen: true, FullscreenSupported: true);
    private static readonly Viewport FullscreenPhone = Phone with { Height = 412, Fullscreen = true };

    private readonly FakeDisplay _display = new();
    private double _timeMs;

    private (GameShell Shell, GameScene Scene) CreateShell(Viewport viewport, PlayerSettings? settings = null)
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepSeconds, maxFrameSeconds: 1), settings, scene: scene, display: _display);
        shell.Start();
        shell.OnViewportChanged(viewport);
        return (shell, scene);
    }

    private GameShell CreatePausedShell(Viewport viewport)
    {
        var (shell, _) = CreateShell(viewport);
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Frame(shell);
        shell.OnKey("Escape", isDown: true);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
        return shell;
    }

    private void Frame(GameShell shell)
    {
        shell.OnFrame(_timeMs, GamepadState.Disconnected, []);
        _timeMs += 1000.0 / 60;
    }

    private static ScreenItem? FullscreenItem(Screen? screen) => screen?.Items.FirstOrDefault(item => item.Id == GameShell.FullscreenItemId);

    private static string[] ItemIds(Screen? screen) => [.. screen!.Items.Select(item => item.Id)];

    [TestMethod]
    public void MainMenu_OnALandscapeTouchScreenWithSupport_OffersFullScreenAfterSettings()
    {
        var (shell, _) = CreateShell(Phone);

        CollectionAssert.AreEqual(
            new[] { GameShell.FreePlayItemId, GameShell.SettingsItemId, GameShell.FullscreenItemId, GameShell.VersionItemId },
            ItemIds(shell.Screens.Top));
        Assert.AreEqual("Full screen", FullscreenItem(shell.Screens.Top)!.Label);
        Assert.IsInstanceOfType<ButtonItem>(FullscreenItem(shell.Screens.Top));
        Assert.IsTrue(shell.FullscreenButtonEnters);
    }

    [TestMethod]
    public void PauseScreen_OnALandscapeTouchScreenWithSupport_OffersFullScreenAfterSettings()
    {
        var shell = CreatePausedShell(Phone);

        CollectionAssert.AreEqual(
            new[] { GameShell.ResumeItemId, GameShell.LevelsItemId, GameShell.SettingsItemId, GameShell.FullscreenItemId, GameShell.MainMenuItemId },
            ItemIds(shell.Screens.Top));
    }

    [TestMethod]
    [DataRow(false, 1280f, 720f, false, DisplayName = "Desktop browser without support")]
    [DataRow(true, 844f, 390f, false, DisplayName = "Browser without support (iPhone Safari)")]
    [DataRow(true, 390f, 844f, true, DisplayName = "Portrait")]
    public void MainMenu_WhereFullScreenIsNotOffered_HasNoButton(bool touch, float width, float height, bool supported)
    {
        var (shell, _) = CreateShell(new Viewport(width, height, 2, touch, FullscreenSupported: supported));

        var mainMenu = shell.Screens.Screens.Single(screen => screen.Id == GameShell.MainMenuScreenId);
        Assert.IsNull(FullscreenItem(mainMenu));
        Assert.IsNull(shell.FullscreenButtonEnters);
    }

    [TestMethod]
    public void PauseScreen_OnTheDesktop_OffersFullScreen()
    {
        var shell = CreatePausedShell(new Viewport(1280, 720, 1, TouchScreen: false, FullscreenSupported: true));

        Assert.AreEqual("Full screen", FullscreenItem(shell.Screens.Top)!.Label);
    }

    [TestMethod]
    public void Button_InFullScreen_ReadsExitFullScreen()
    {
        var (shell, _) = CreateShell(FullscreenPhone);

        Assert.AreEqual("Exit full screen", FullscreenItem(shell.Screens.Top)!.Label);
        Assert.IsFalse(shell.FullscreenButtonEnters);
    }

    [TestMethod]
    public void Button_InGerman_IsTranslated()
    {
        var (shell, _) = CreateShell(Phone, new PlayerSettings("de", UnitSystem.Metric));

        Assert.AreEqual("Vollbild", FullscreenItem(shell.Screens.Top)!.Label);
        shell.OnViewportChanged(FullscreenPhone);
        Assert.AreEqual("Vollbild beenden", FullscreenItem(shell.Screens.Top)!.Label);
    }

    [TestMethod]
    public void Activate_WhileWindowed_RequestsFullScreen()
    {
        var (shell, _) = CreateShell(Phone);

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FullscreenItemId);

        CollectionAssert.AreEqual(new[] { "request" }, _display.Calls);
        Assert.AreEqual("Full screen", FullscreenItem(shell.Screens.Top)!.Label, "The label follows the browser's report, not the request.");
    }

    [TestMethod]
    public void Activate_InFullScreen_ExitsFullScreen()
    {
        var shell = CreatePausedShell(FullscreenPhone);

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.FullscreenItemId);

        CollectionAssert.AreEqual(new[] { "exit" }, _display.Calls);
        Assert.AreEqual(GameState.Paused, shell.States.Current, "The button changes nothing else.");
    }

    [TestMethod]
    public void Confirm_WithTheKeyboard_RequestsFullScreen()
    {
        var (shell, _) = CreateShell(Phone);
        shell.FocusItem(GameShell.MainMenuScreenId, GameShell.FullscreenItemId);

        shell.OnKey("Enter", isDown: true);

        CollectionAssert.AreEqual(new[] { "request" }, _display.Calls);
    }

    [TestMethod]
    public void Activate_WithoutADisplay_DoesNothing()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), scene: scene);
        shell.Start();
        shell.OnViewportChanged(Phone);

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FullscreenItemId);
        shell.OnViewportChanged(FullscreenPhone);
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FullscreenItemId);

        Assert.AreEqual(GameShell.MainMenuScreenId, shell.Screens.Top?.Id);
    }

    [TestMethod]
    public void ViewportReport_EnteringAndLeavingFullScreen_UpdatesTheOpenMainMenuAndKeepsTheFocus()
    {
        var (shell, _) = CreateShell(Phone);
        shell.FocusItem(GameShell.MainMenuScreenId, GameShell.FullscreenItemId);

        shell.OnViewportChanged(FullscreenPhone);

        Assert.AreEqual("Exit full screen", shell.Screens.Top!.FocusedItem!.Label);
        Assert.AreEqual(GameShell.FullscreenItemId, shell.Screens.Top.FocusedItem.Id);

        shell.OnViewportChanged(Phone);

        Assert.AreEqual("Full screen", FullscreenItem(shell.Screens.Top)!.Label);
        Assert.AreEqual(GameShell.FullscreenItemId, shell.Screens.Top.FocusedItem?.Id);
    }

    [TestMethod]
    public void ViewportReport_LeavingFullScreen_UpdatesThePauseScreenUnderTheSettings()
    {
        var shell = CreatePausedShell(FullscreenPhone);
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.SettingsItemId);

        shell.OnViewportChanged(Phone);

        var pause = shell.Screens.Screens.Single(screen => screen.Id == GameShell.PauseScreenId);
        Assert.AreEqual("Full screen", FullscreenItem(pause)!.Label);
        Assert.AreEqual(GameShell.SettingsScreenId, shell.Screens.Top?.Id, "The settings stay open.");
    }

    [TestMethod]
    public void ViewportReport_LeavingFullScreenWhilePlaying_DoesNotPause()
    {
        var (shell, _) = CreateShell(FullscreenPhone);
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Frame(shell);

        shell.OnViewportChanged(Phone);
        Frame(shell);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count);
    }

    [TestMethod]
    public void ViewportReport_TurningUprightAndBack_HidesAndShowsTheButton()
    {
        var (shell, _) = CreateShell(Phone);

        shell.OnViewportChanged(Phone with { Width = 390, Height = 844 });

        var mainMenu = shell.Screens.Screens.Single(screen => screen.Id == GameShell.MainMenuScreenId);
        Assert.IsNull(FullscreenItem(mainMenu));
        Assert.IsTrue(shell.IsRotateHintShown);

        shell.OnViewportChanged(Phone);

        Assert.IsNotNull(FullscreenItem(shell.Screens.Top));
        Assert.IsFalse(shell.IsRotateHintShown);
    }

    [TestMethod]
    public void ViewportReport_TurningUprightInFullScreen_ShowsTheRotateHint()
    {
        var shell = CreatePausedShell(FullscreenPhone);

        shell.OnViewportChanged(FullscreenPhone with { Width = 412, Height = 915 });

        Assert.AreEqual(GameShell.RotateScreenId, shell.Screens.Top?.Id);
        Assert.IsTrue(shell.Snapshot().Display.Fullscreen);
    }

    [TestMethod]
    public void ViewportReport_SupportGoesAway_RemovesTheButton()
    {
        var (shell, _) = CreateShell(Phone);

        shell.OnViewportChanged(Phone with { FullscreenSupported = false });

        Assert.IsNull(FullscreenItem(shell.Screens.Top));
    }

    [TestMethod]
    public void ViewportReport_UprightWindowWithAFinePointer_KeepsTheButton()
    {
        var (shell, _) = CreateShell(Phone with { TouchScreen = false });

        shell.OnViewportChanged(Phone with { TouchScreen = false, Width = 400, Height = 800 });

        Assert.IsNotNull(FullscreenItem(shell.Screens.Top));
        Assert.IsFalse(shell.IsRotateHintShown);
    }

    [TestMethod]
    public void ViewportReport_WithoutAButtonChange_KeepsTheScreen()
    {
        var (shell, _) = CreateShell(Phone);
        var mainMenu = shell.Screens.Top;

        shell.OnViewportChanged(Phone with { Width = 900, DevicePixelRatio = 2 });

        Assert.AreSame(mainMenu, shell.Screens.Top);
    }

    [TestMethod]
    public void Snapshot_ReportsSupportAndState()
    {
        var (shell, _) = CreateShell(Phone);

        Assert.AreEqual(new DisplaySnapshot(FullscreenSupported: true, Fullscreen: false), shell.Snapshot().Display);

        shell.OnViewportChanged(FullscreenPhone);

        Assert.AreEqual(new DisplaySnapshot(FullscreenSupported: true, Fullscreen: true), shell.Snapshot().Display);
    }

    [TestMethod]
    public void Snapshot_BeforeAnyReport_IsWindowedWithoutSupport()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());

        Assert.AreEqual(new DisplaySnapshot(FullscreenSupported: false, Fullscreen: false), shell.Snapshot().Display);
    }
}
