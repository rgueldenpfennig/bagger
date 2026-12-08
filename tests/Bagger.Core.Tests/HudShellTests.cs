using Bagger.Core.Excavators;
using Bagger.Core.Hud;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.States;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class HudShellTests
{
    private const double StepMs = 100;

    private static (GameShell Shell, GameScene Scene) CreatePlayingShell(PlayerSettings? settings = null)
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1), settings ?? new PlayerSettings("en", UnitSystem.Metric), scene);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        return (shell, scene);
    }

    private static void Press(GameShell shell, string code)
    {
        shell.OnKey(code, isDown: true);
        shell.OnKey(code, isDown: false);
    }

    private static HudModel TakeHud(GameShell shell)
    {
        Assert.IsTrue(shell.TryTakeHudUpdate(out var hud), "Expected a HUD update.");
        return hud;
    }

    [TestMethod]
    public void MainMenu_HidesHudAndKeyHelp()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), scene: scene);
        shell.Start();

        Assert.IsFalse(shell.HudVisible);
        Assert.IsFalse(shell.KeyHelpVisible);
        Assert.AreEqual(HudModel.Hidden, TakeHud(shell));
    }

    [TestMethod]
    public void FreePlay_ShowsHudAndKeyHelpOnFirstLoad()
    {
        var (shell, _) = CreatePlayingShell();

        var hud = TakeHud(shell);

        Assert.IsTrue(hud.Visible);
        Assert.IsTrue(hud.KeyHelpVisible);
        Assert.IsTrue(shell.Snapshot().KeyHelpVisible);
        Assert.AreEqual("Bucket", hud.Tool);
        Assert.AreEqual($"0.0{UnitFormatter.NoBreakSpace}km/h", hud.Speed);
        Assert.AreEqual("Chase", hud.Camera);
        Assert.AreEqual(string.Empty, hud.Fill);
    }

    [TestMethod]
    public void TryTakeHudUpdate_NothingChanged_NoPush()
    {
        var (shell, _) = CreatePlayingShell();
        TakeHud(shell);

        shell.OnFrame(0);
        shell.OnFrame(StepMs);

        Assert.IsFalse(shell.TryTakeHudUpdate(out _));
    }

    [TestMethod]
    public void KeyH_TogglesTheKeyHelp_AndIsConsumed()
    {
        var (shell, _) = CreatePlayingShell();

        Assert.IsTrue(shell.OnKey("KeyH", isDown: true), "KeyH is consumed.");
        shell.OnKey("KeyH", isDown: false);

        Assert.IsFalse(shell.KeyHelpVisible);
        Assert.IsFalse(shell.Snapshot().KeyHelpVisible);
        Assert.IsTrue(shell.HudVisible, "The HUD stays.");
        Assert.DoesNotContain("KeyH", shell.Snapshot().HeldKeys, "The game never sees KeyH.");

        Press(shell, "KeyH");

        Assert.IsTrue(shell.KeyHelpVisible);
    }

    [TestMethod]
    public void KeyH_RepeatIsIgnored()
    {
        var (shell, _) = CreatePlayingShell();

        shell.OnKey("KeyH", isDown: true);
        shell.OnKey("KeyH", isDown: true);
        shell.OnKey("KeyH", isDown: true);

        Assert.IsFalse(shell.KeyHelpVisible);
    }

    [TestMethod]
    public void KeyH_BeforeStart_IsNotConsumed()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());

        Assert.IsFalse(shell.OnKey("KeyH", isDown: true));
        shell.OnKey("KeyH", isDown: false);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);

        Assert.IsTrue(shell.KeyHelpVisible, "Still in its initial state.");
    }

    [TestMethod]
    public void ModalScreen_HidesKeyHelp_IgnoresKeyH_AndRestoresTheToggledState()
    {
        var (shell, _) = CreatePlayingShell();

        Press(shell, "Escape");

        Assert.AreEqual(GameState.Paused, shell.States.Current, "Escape keeps pausing.");
        Assert.IsFalse(shell.KeyHelpVisible);
        Assert.IsFalse(shell.HudVisible);
        Assert.IsFalse(shell.OnKey("KeyH", isDown: true), "KeyH means nothing on a screen.");
        shell.OnKey("KeyH", isDown: false);

        Press(shell, "Escape");

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.IsTrue(shell.KeyHelpVisible, "Back in its toggled state (on).");

        Press(shell, "KeyH");
        Press(shell, "KeyM");
        Assert.IsTrue(shell.IsGarageOpen);
        Press(shell, "Escape");

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.IsFalse(shell.KeyHelpVisible, "Back in its toggled state (off).");
    }

    [TestMethod]
    public void KeyHelp_ToggleIsPushedImmediately()
    {
        var (shell, _) = CreatePlayingShell();
        TakeHud(shell);

        Press(shell, "KeyH");

        Assert.IsFalse(TakeHud(shell).KeyHelpVisible);
    }

    [TestMethod]
    public void Driving_UpdatesTheSpeedAtAThrottledRate()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnFrame(0);
        TakeHud(shell);

        shell.OnKey("KeyW", isDown: true);
        shell.OnFrame(StepMs);
        Assert.IsFalse(shell.TryTakeHudUpdate(out _), "Within the interval.");
        shell.OnFrame(3 * StepMs);

        var hud = TakeHud(shell);
        Assert.AreNotEqual($"0.0{UnitFormatter.NoBreakSpace}km/h", hud.Speed);
        StringAssert.EndsWith(hud.Speed, "km/h");
    }

    [TestMethod]
    public void ToolAndCameraChanges_AreShown()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnFrame(0);
        TakeHud(shell);

        Press(shell, "KeyT");
        Press(shell, "KeyC");
        shell.OnFrame(StepMs);

        var hud = TakeHud(shell);
        Assert.AreEqual("Ditch bucket", hud.Tool);
        Assert.AreEqual("Cab", hud.Camera);
    }

    [TestMethod]
    public void HudTexts_FirstCallAndLanguageChange_ArePushed()
    {
        var (shell, _) = CreatePlayingShell();

        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var english));
        Assert.AreEqual("Controls", HudJson.Deserialize(english).KeyHelp.Title);
        Assert.IsFalse(shell.TryTakeHudTextsUpdate(out _), "Unchanged.");

        shell.Settings.Language = "de";

        Assert.IsTrue(shell.TryTakeHudTextsUpdate(out var german));
        Assert.AreEqual("Steuerung", HudJson.Deserialize(german).KeyHelp.Title);
        Assert.AreEqual("Tieflöffel", TakeHud(shell).Tool);
    }

    [TestMethod]
    public void WithoutScene_KeyHelpButNoHud()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);

        var hud = TakeHud(shell);

        Assert.IsFalse(hud.Visible);
        Assert.IsTrue(hud.KeyHelpVisible);
        Assert.AreEqual(Input.InputDevice.Keyboard, shell.ActiveBindings.Device);
    }
}
