using Bagger.Core.Excavators;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GarageTests
{
    private const double StepMs = 100;

    private static (GameShell Shell, GameScene Scene, RecordingGame Game) CreatePlayingShell(PartsCatalog? catalog = null, PlayerSettings? settings = null)
    {
        var scene = new GameScene(catalog);
        var game = new RecordingGame();
        var shell = new GameShell(game, new FakeGraphicsDevice(), new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1), settings, scene);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        return (shell, scene, game);
    }

    private static void Press(GameShell shell, string code)
    {
        shell.OnKey(code, isDown: true);
        shell.OnKey(code, isDown: false);
    }

    private static OptionGroupItem Group(GameShell shell, string itemId) =>
        (OptionGroupItem)shell.Screens.Top!.Items.Single(item => item.Id == itemId);

    private static string[] ItemIds(GameShell shell) => [.. shell.Screens.Top!.Items.Select(item => item.Id)];

    [TestMethod]
    public void Start_HasTheGarageClosed()
    {
        var (shell, _, _) = CreatePlayingShell();

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.IsFalse(shell.Snapshot().MenuOpen);
        Assert.AreEqual("tracked", shell.Snapshot().Excavator?.Undercarriage);
        Assert.AreEqual("bucket", shell.Snapshot().Excavator?.Tool);
    }

    [TestMethod]
    public void KeyM_OpensAndClosesTheGarage()
    {
        var (shell, _, _) = CreatePlayingShell();

        Assert.IsTrue(shell.OnKey(GameShell.GarageKey, isDown: true), "KeyM is consumed.");
        shell.OnKey(GameShell.GarageKey, isDown: false);

        Assert.IsTrue(shell.IsGarageOpen);
        Assert.IsTrue(shell.Snapshot().MenuOpen);
        Assert.AreEqual(GameShell.GarageScreenId, shell.Screens.Top?.Id);
        Assert.AreEqual(GameState.Playing, shell.States.Current, "The garage is a menu over the running game.");

        Assert.IsTrue(shell.OnKey(GameShell.GarageKey, isDown: true));
        shell.OnKey(GameShell.GarageKey, isDown: false);

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.AreEqual(0, shell.Screens.Count);
    }

    [TestMethod]
    public void KeyM_HeldDown_DoesNotToggleAgain()
    {
        var (shell, _, _) = CreatePlayingShell();

        shell.OnKey(GameShell.GarageKey, isDown: true);
        shell.OnKey(GameShell.GarageKey, isDown: true);

        Assert.IsTrue(shell.IsGarageOpen);
        shell.OnKey(GameShell.GarageKey, isDown: false);
        shell.OnKey(GameShell.GarageKey, isDown: true);
        shell.OnKey(GameShell.GarageKey, isDown: true);
        Assert.IsFalse(shell.IsGarageOpen);
    }

    [TestMethod]
    public void Escape_ClosesTheGarageWithoutPausing()
    {
        var (shell, _, _) = CreatePlayingShell();
        Press(shell, GameShell.GarageKey);

        Press(shell, "Escape");

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void BackButton_ClosesTheGarage()
    {
        var (shell, scene, _) = CreatePlayingShell();
        shell.OpenGarage();

        shell.ActivateItem(GameShell.GarageScreenId, GameShell.BackItemId);

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.AreEqual(1, scene.SpawnCount, "Back does not respawn.");
    }

    [TestMethod]
    public void KeyM_OutsidePlay_DoesNotOpenTheGarage()
    {
        var scene = new GameScene();
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice(), settings: null, scene: scene);
        shell.Start();

        Press(shell, GameShell.GarageKey);
        Assert.IsFalse(shell.IsGarageOpen, "Not from the main menu.");
        Assert.IsFalse(shell.OpenGarage());

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Press(shell, "Escape");
        Press(shell, GameShell.GarageKey);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id, "Not while paused.");
    }

    [TestMethod]
    public void WithoutScene_ThereIsNoGarage()
    {
        var game = new RecordingGame();
        var shell = new GameShell(game, new FakeGraphicsDevice(), new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1));
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);

        Assert.IsFalse(shell.OnKey(GameShell.GarageKey, isDown: true), "KeyM goes to the game.");
        Assert.IsFalse(shell.CanOpenGarage);
        Assert.IsFalse(shell.OpenGarage());
        Assert.IsNull(shell.Snapshot().Excavator);
        shell.OnFrame(0);
        shell.OnFrame(StepMs);
        Assert.IsTrue(game.Updates.Single().Input.IsHeld(GameShell.GarageKey));
    }

    [TestMethod]
    public void OpenGarage_ReleasesHeldKeysAndSuppressesGameInput()
    {
        var (shell, _, game) = CreatePlayingShell();
        shell.OnKey("KeyW", isDown: true);

        shell.OpenGarage();
        shell.OnKey("KeyA", isDown: true);
        shell.OnFrame(0);
        shell.OnFrame(StepMs);

        Assert.IsEmpty(shell.Snapshot().HeldKeys);
        var update = game.Updates.Single();
        Assert.IsFalse(update.Input.IsHeld("KeyW"));
        Assert.IsFalse(update.Input.IsHeld("KeyA"));
    }

    [TestMethod]
    public void Garage_OffersTheCatalogWithTheCurrentConfigurationPreselected()
    {
        var (shell, scene, _) = CreatePlayingShell(settings: new PlayerSettings("en", UnitSystem.Metric));
        scene.TryRespawn(new ExcavatorSelection("wheeled", "ditch-bucket"), out _);

        shell.OpenGarage();

        var screen = shell.Screens.Top!;
        Assert.AreEqual("Garage", screen.Title);
        CollectionAssert.AreEqual(new[] { GameShell.UndercarriageItemId, GameShell.ToolItemId, GameShell.RespawnItemId, GameShell.BackItemId }, ItemIds(shell));
        var undercarriage = Group(shell, GameShell.UndercarriageItemId);
        var tool = Group(shell, GameShell.ToolItemId);
        Assert.AreEqual("Undercarriage", undercarriage.Label);
        CollectionAssert.AreEqual(new[] { "Tracked", "Wheeled" }, undercarriage.Options.ToArray());
        Assert.AreEqual(1, undercarriage.Selected);
        Assert.AreEqual("Tool", tool.Label);
        CollectionAssert.AreEqual(new[] { "Bucket · 0.7 m³", "Ditch bucket · 0.9 m³" }, tool.Options.ToArray());
        Assert.AreEqual(1, tool.Selected);
        Assert.AreEqual(GameShell.UndercarriageItemId, screen.FocusedItem?.Id);
    }

    [TestMethod]
    public void Garage_ShowsCapacitiesInImperialAndGerman()
    {
        var (shell, _, _) = CreatePlayingShell(settings: new PlayerSettings("de", UnitSystem.Imperial));

        shell.OpenGarage();

        Assert.AreEqual("Unterwagen", Group(shell, GameShell.UndercarriageItemId).Label);
        CollectionAssert.AreEqual(new[] { "Raupenfahrwerk", "Radfahrwerk" }, Group(shell, GameShell.UndercarriageItemId).Options.ToArray());
        CollectionAssert.AreEqual(new[] { "Tieflöffel · 0,9 yd³", "Grabenräumlöffel · 1,2 yd³" }, Group(shell, GameShell.ToolItemId).Options.ToArray());
        Assert.AreEqual("Neu aufstellen", shell.Screens.Top!.Items.Single(item => item.Id == GameShell.RespawnItemId).Label);
    }

    [TestMethod]
    public void Respawn_AppliesTheSelectionAndClosesTheGarage()
    {
        var (shell, scene, _) = CreatePlayingShell();
        var old = scene.Excavator;
        shell.OpenGarage();

        shell.ActivateItem(GameShell.GarageScreenId, GameShell.UndercarriageItemId, option: 1);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 1);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.RespawnItemId);

        Assert.IsFalse(shell.IsGarageOpen);
        Assert.AreNotSame(old, scene.Excavator);
        var snapshot = shell.Snapshot().Excavator!;
        Assert.AreEqual(("wheeled", "ditch-bucket", 2), (snapshot.Undercarriage, snapshot.Tool, snapshot.SpawnCount));
        Assert.AreEqual(scene.Excavator.Definition.DefaultJointAngles, snapshot.Joints);
    }

    [TestMethod]
    public void Respawn_WithKeyboardOnly()
    {
        var (shell, scene, _) = CreatePlayingShell();
        Press(shell, GameShell.GarageKey);

        Press(shell, "ArrowRight");     // undercarriage → wheeled
        Press(shell, "ArrowDown");
        Press(shell, "ArrowDown");      // → respawn
        Press(shell, "Enter");

        Assert.AreEqual(new ExcavatorSelection("wheeled", "bucket"), scene.Selection);
        Assert.IsFalse(shell.IsGarageOpen);
    }

    [TestMethod]
    public void ClosingWithoutRespawn_KeepsTheExcavatorAndForgetsTheSelection()
    {
        var (shell, scene, _) = CreatePlayingShell();
        shell.OpenGarage();
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 1);

        Press(shell, "Escape");
        shell.OpenGarage();

        Assert.AreEqual(new ExcavatorSelection("tracked", "bucket"), scene.Selection);
        Assert.AreEqual(0, Group(shell, GameShell.ToolItemId).Selected, "The garage shows the current tool again.");
    }

    [TestMethod]
    public void Respawn_InvalidSelection_KeepsTheExcavatorAndShowsAReadableError()
    {
        var (shell, scene, _) = CreatePlayingShell(PartsCatalogTests.CatalogWithMiniBucket());
        var current = scene.Excavator;
        shell.OpenGarage();
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 2);

        shell.ActivateItem(GameShell.GarageScreenId, GameShell.RespawnItemId);

        Assert.IsTrue(shell.IsGarageOpen);
        Assert.AreSame(current, scene.Excavator);
        Assert.AreEqual(1, scene.SpawnCount);
        CollectionAssert.AreEqual(new[] { GameShell.UndercarriageItemId, GameShell.ToolItemId, GameShell.ErrorItemId, GameShell.RespawnItemId, GameShell.BackItemId }, ItemIds(shell));
        var error = shell.Screens.Top!.Items.Single(item => item.Id == GameShell.ErrorItemId);
        Assert.AreEqual(ScreenItemKind.Text, error.Kind);
        Assert.AreEqual("Bucket does not fit the quick coupler of the stick.", error.Label);
        Assert.AreEqual(GameShell.RespawnItemId, shell.Screens.Top!.FocusedItem?.Id, "The focus stays on Respawn.");
        Assert.AreEqual(2, Group(shell, GameShell.ToolItemId).Selected, "The selection is kept.");
    }

    [TestMethod]
    public void ChangingTheSelection_ClearsTheError()
    {
        var (shell, _, _) = CreatePlayingShell(PartsCatalogTests.CatalogWithMiniBucket());
        shell.OpenGarage();
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 2);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.RespawnItemId);

        shell.ActivateItem(GameShell.GarageScreenId, GameShell.UndercarriageItemId, option: 1);

        CollectionAssert.DoesNotContain(ItemIds(shell), GameShell.ErrorItemId);
        Assert.AreEqual(1, Group(shell, GameShell.UndercarriageItemId).Selected);
        Assert.AreEqual(2, Group(shell, GameShell.ToolItemId).Selected);

        shell.ActivateItem(GameShell.GarageScreenId, GameShell.RespawnItemId);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 0);
        CollectionAssert.DoesNotContain(ItemIds(shell), GameShell.ErrorItemId);
    }

    [TestMethod]
    public void LanguageChange_RebuildsTheGarageKeepingSelectionAndError()
    {
        var (shell, _, _) = CreatePlayingShell(PartsCatalogTests.CatalogWithMiniBucket());
        shell.OpenGarage();
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.UndercarriageItemId, option: 1);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.ToolItemId, option: 2);
        shell.ActivateItem(GameShell.GarageScreenId, GameShell.RespawnItemId);

        shell.Settings.Language = "de";

        Assert.AreEqual("Unterwagen", Group(shell, GameShell.UndercarriageItemId).Label);
        Assert.AreEqual(1, Group(shell, GameShell.UndercarriageItemId).Selected);
        Assert.AreEqual(2, Group(shell, GameShell.ToolItemId).Selected);
        Assert.AreEqual("Tieflöffel passt nicht an den Schnellwechsler des Stiels.", shell.Screens.Top!.Items.Single(item => item.Id == GameShell.ErrorItemId).Label);
    }

    [TestMethod]
    public void Pause_OverTheGarage_ResumesBackToIt_AndMainMenuClosesBoth()
    {
        var (shell, _, _) = CreatePlayingShell();
        shell.OpenGarage();

        shell.OnFocusLost();
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
        Assert.IsTrue(shell.Snapshot().MenuOpen, "The garage is still open under the pause screen.");
        Press(shell, GameShell.GarageKey);
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id, "KeyM only closes the garage when it is on top.");
        Press(shell, "Escape");
        Assert.AreEqual(GameShell.GarageScreenId, shell.Screens.Top?.Id);

        shell.OnFocusLost();
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.MainMenuItemId);

        CollectionAssert.AreEqual(new[] { GameShell.MainMenuScreenId }, shell.Screens.Screens.Select(s => s.Id).ToArray());
        Assert.IsFalse(shell.IsGarageOpen);
    }

    [TestMethod]
    public void GarageButton_ShowsOnlyWhileTheGarageCanOpen()
    {
        var scene = new GameScene();
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice(), scene: scene);
        shell.Start();
        Assert.IsTrue(shell.TryTakePageUpdate(out var menu));
        Assert.AreEqual(new PageText("en", "Bagger game", "Garage (M)", false), menu);

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        Assert.IsTrue(shell.TryTakePageUpdate(out var playing));
        Assert.IsTrue(playing.ShowGarageButton);

        shell.OpenGarage();
        Assert.IsTrue(shell.TryTakePageUpdate(out var garage));
        Assert.IsFalse(garage.ShowGarageButton, "Hidden while a screen is open.");
    }

    [TestMethod]
    public void DescribeError_TranslatesEveryProblem()
    {
        var english = Translations.For("en");
        var german = Translations.For("de");
        var missing = new DefinitionError(DefinitionProblem.MissingComponent, ComponentKind.Stick, null, null, "");
        var coupler = new DefinitionError(DefinitionProblem.CouplerMismatch, ComponentKind.Tool, "ditch-bucket", TextKeys.PartDitchBucket, "");
        var couplerWithoutName = coupler with { PartNameKey = null };
        var unknown = new DefinitionError(DefinitionProblem.UnknownPart, ComponentKind.Undercarriage, "hover", null, "");

        Assert.AreEqual("Stick is missing.", GameShell.DescribeError(missing, english));
        Assert.AreEqual("Stiel fehlt.", GameShell.DescribeError(missing, german));
        Assert.AreEqual("Ditch bucket does not fit the quick coupler of the stick.", GameShell.DescribeError(coupler, english));
        Assert.AreEqual("ditch-bucket does not fit the quick coupler of the stick.", GameShell.DescribeError(couplerWithoutName, english));
        Assert.AreEqual("Unknown part: hover", GameShell.DescribeError(unknown, english));
        Assert.AreEqual("Unbekanntes Bauteil: hover", GameShell.DescribeError(unknown, german));
        Assert.ThrowsExactly<ArgumentNullException>(() => GameShell.DescribeError(null!, english));
        Assert.ThrowsExactly<ArgumentNullException>(() => GameShell.DescribeError(missing, null!));
    }

    [TestMethod]
    [DataRow(ComponentKind.Undercarriage, "Undercarriage is missing.")]
    [DataRow(ComponentKind.UpperStructure, "Upper structure is missing.")]
    [DataRow(ComponentKind.Boom, "Boom is missing.")]
    [DataRow(ComponentKind.Tool, "Tool is missing.")]
    public void DescribeError_NamesEverySlot(ComponentKind kind, string expected)
    {
        var error = new DefinitionError(DefinitionProblem.MissingComponent, kind, null, null, "");

        Assert.AreEqual(expected, GameShell.DescribeError(error, Translations.For("en")));
    }
}
