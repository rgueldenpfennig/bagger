using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.Soil;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class LevelMenuTests
{
    private const double StepMs = 1000.0 / 60;

    private static (GameShell Shell, GameScene Scene) CreatePausedShell(PlayerSettings? settings = null)
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1), settings, scene);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnKey("Escape", isDown: true);
        shell.OnKey("Escape", isDown: false);
        return (shell, scene);
    }

    private static string[] ItemIds(Screen? screen) => [.. screen!.Items.Select(item => item.Id)];

    [TestMethod]
    public void PauseScreen_WithAScene_OffersTheLevelMenuAfterResume()
    {
        var (shell, _) = CreatePausedShell();

        CollectionAssert.AreEqual(
            new[] { GameShell.ResumeItemId, GameShell.LevelsItemId, GameShell.SettingsItemId, GameShell.MainMenuItemId },
            ItemIds(shell.Screens.Top));
        Assert.AreEqual("Levels", shell.Screens.Top!.Items[1].Label);
    }

    [TestMethod]
    public void PauseScreen_WithoutAScene_HasNoLevelMenu()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnKey("Escape", isDown: true);

        CollectionAssert.DoesNotContain(ItemIds(shell.Screens.Top), GameShell.LevelsItemId);
    }

    [TestMethod]
    public void LevelMenu_ListsEveryLevelWithTheLoadedOneFocused()
    {
        var (shell, _) = CreatePausedShell();

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);

        var screen = shell.Screens.Top!;
        Assert.AreEqual(GameShell.LevelsScreenId, screen.Id);
        Assert.AreEqual("Choose a level", screen.Title);
        CollectionAssert.AreEqual(new[] { "flat", "test-slope", "test-pit", GameShell.BackItemId }, ItemIds(screen));
        CollectionAssert.AreEqual(new[] { "Flat ground", "Test slope", "Test pit", "Back" }, screen.Items.Select(item => item.Label).ToArray());
        Assert.AreEqual("flat", screen.FocusedItem?.Id);
        Assert.AreEqual(GameState.Paused, shell.States.Current);
    }

    [TestMethod]
    public void LevelMenu_FocusesTheLevelLoadedLast()
    {
        var (shell, scene) = CreatePausedShell();
        scene.LoadLevel(TestTerrain.TestPit);

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);

        Assert.AreEqual("test-pit", shell.Screens.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void LevelMenu_ForASceneWithItsOwnSoil_FocusesTheFirstLevel()
    {
        var scene = new GameScene(soil: new HeightfieldSoil());
        var shell = new GameShell(scene, new FakeGraphicsDevice(), scene: scene);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnKey("Escape", isDown: true);

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);

        Assert.AreEqual("flat", shell.Screens.Top?.FocusedItem?.Id);
        Assert.IsNull(shell.Snapshot().Level);
    }

    [TestMethod]
    public void ChoosingALevel_LoadsItAndResumesPlay()
    {
        var (shell, scene) = CreatePausedShell();
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);

        shell.ActivateItem(GameShell.LevelsScreenId, "test-slope");

        Assert.AreEqual(TestTerrain.TestSlope, scene.Level);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.IsEmpty(shell.Screens.Screens);
        var snapshot = shell.Snapshot();
        Assert.AreEqual("test-slope", snapshot.Level);
        Assert.IsGreaterThan(64.0 * 64 * 4, snapshot.SoilVolume!.Value, "The ramp adds soil.");
    }

    [TestMethod]
    public void Back_ReturnsToThePauseScreenWithoutChangingTheLevel()
    {
        var (shell, scene) = CreatePausedShell();
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);
        var soil = scene.Soil;

        shell.ActivateItem(GameShell.LevelsScreenId, GameShell.BackItemId);

        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
        Assert.AreSame(soil, scene.Soil);
        shell.OnKey("Enter", isDown: false);
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);
        shell.OnKey("Escape", isDown: true);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id, "Escape goes back too.");
    }

    [TestMethod]
    public void LevelMenu_IsRebuiltInTheNewLanguage()
    {
        var settings = new PlayerSettings(Translations.FallbackLanguage, UnitSystem.Metric);
        var (shell, _) = CreatePausedShell(settings);
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.LevelsItemId);

        settings.Language = "de";

        Assert.AreEqual("Level wählen", shell.Screens.Top?.Title);
        Assert.AreEqual("Testgrube", shell.Screens.Top?.Items[2].Label);
    }
}
