using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameShellTests
{
    private const double StepMs = 100;

    private static (GameShell Shell, RecordingGame Game) CreateShell(bool start = true)
    {
        var game = new RecordingGame();
        var shell = new GameShell(game, new FakeGraphicsDevice(), new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1));
        if (start)
        {
            shell.Start();
        }

        return (shell, game);
    }

    private static (GameShell Shell, RecordingGame Game) CreatePlayingShell()
    {
        var (shell, game) = CreateShell();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        return (shell, game);
    }

    private static void Press(GameShell shell, string code)
    {
        shell.OnKey(code, isDown: true);
        shell.OnKey(code, isDown: false);
    }

    private static string[] ScreenIds(GameShell shell) => [.. shell.Screens.Screens.Select(s => s.Id)];

    [TestMethod]
    public void NewShell_IsInBootWithoutScreensAndDoesNotSimulate()
    {
        var (shell, game) = CreateShell(start: false);

        shell.OnFrame(0);
        shell.OnFrame(5 * StepMs);

        Assert.AreEqual(GameState.Boot, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count);
        Assert.IsEmpty(game.Updates);
        Assert.HasCount(2, game.Renders);
    }

    [TestMethod]
    public void Start_OpensMainMenuWithFreePlayFocused()
    {
        var (shell, _) = CreateShell();

        Assert.AreEqual(GameState.MainMenu, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.MainMenuScreenId }, ScreenIds(shell));
        Assert.AreEqual("Bagger", shell.Screens.Top?.Title);
        Assert.AreEqual(GameShell.FreePlayItemId, shell.Screens.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void MainMenu_RendersButDoesNotTick()
    {
        var (shell, game) = CreateShell();

        shell.OnFrame(0);
        shell.OnFrame(3 * StepMs);

        Assert.IsEmpty(game.Updates);
        Assert.HasCount(2, game.Renders);
        Assert.AreEqual(0, shell.Loop.Tick);
    }

    [TestMethod]
    public void FreePlay_ClosesMenuAndStartsTicking()
    {
        var (shell, game) = CreatePlayingShell();

        shell.OnFrame(0);
        shell.OnFrame(2 * StepMs);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count);
        Assert.HasCount(2, game.Updates);
    }

    [TestMethod]
    public void EnterOnMainMenu_StartsFreePlay()
    {
        var (shell, _) = CreateShell();

        Press(shell, "Enter");

        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void EscapeOnMainMenu_DoesNothing()
    {
        var (shell, _) = CreateShell();

        Press(shell, "Escape");

        Assert.AreEqual(GameState.MainMenu, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.MainMenuScreenId }, ScreenIds(shell));
    }

    [TestMethod]
    [DataRow("Escape")]
    [DataRow("KeyP")]
    public void PauseKey_WhilePlaying_OpensPauseScreen(string code)
    {
        var (shell, _) = CreatePlayingShell();

        Press(shell, code);

        Assert.AreEqual(GameState.Paused, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.PauseScreenId }, ScreenIds(shell));
        Assert.AreEqual(GameShell.ResumeItemId, shell.Screens.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void Paused_RendersButDoesNotTick()
    {
        var (shell, game) = CreatePlayingShell();
        shell.OnFrame(0);
        shell.OnFrame(2 * StepMs);
        Press(shell, "Escape");

        shell.OnFrame(5 * StepMs);
        shell.OnFrame(9 * StepMs);

        Assert.HasCount(2, game.Updates);
        Assert.HasCount(4, game.Renders);
        Assert.AreEqual(2, shell.Loop.Tick);
    }

    [TestMethod]
    public void EscapeWhilePaused_Resumes()
    {
        var (shell, _) = CreatePlayingShell();
        Press(shell, "Escape");

        Press(shell, "Escape");

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.AreEqual(0, shell.Screens.Count);
    }

    [TestMethod]
    public void ResumeButton_ContinuesWithoutCatchingUp()
    {
        var (shell, game) = CreatePlayingShell();
        shell.OnFrame(0);
        Press(shell, "KeyP");
        shell.OnFrame(50 * StepMs);

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.ResumeItemId);
        shell.OnFrame(51 * StepMs);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.HasCount(1, game.Updates);
    }

    [TestMethod]
    public void ArrowDownAndEnterOnPause_ReturnsToMainMenu()
    {
        var (shell, _) = CreatePlayingShell();
        Press(shell, "Escape");

        Press(shell, "ArrowDown");
        Assert.AreEqual(GameShell.MainMenuItemId, shell.Screens.Top?.FocusedItem?.Id);
        Press(shell, "Enter");

        Assert.AreEqual(GameState.MainMenu, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.MainMenuScreenId }, ScreenIds(shell));
        Assert.AreEqual(GameShell.FreePlayItemId, shell.Screens.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void ShiftTab_MovesFocusUp()
    {
        var (shell, _) = CreatePlayingShell();
        Press(shell, "Escape");
        Press(shell, "Tab");
        Assert.AreEqual(GameShell.MainMenuItemId, shell.Screens.Top?.FocusedItem?.Id);

        shell.OnKey("ShiftLeft", isDown: true);
        Press(shell, "Tab");

        Assert.AreEqual(GameShell.ResumeItemId, shell.Screens.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void HeldArrow_RepeatsButHeldEnterAndEscapeDoNot()
    {
        var (shell, _) = CreatePlayingShell();
        Press(shell, "Escape");

        // Browser auto-repeat: several keydowns without keyup.
        shell.OnKey("ArrowDown", isDown: true);
        shell.OnKey("ArrowDown", isDown: true);
        Assert.AreEqual(GameShell.ResumeItemId, shell.Screens.Top?.FocusedItem?.Id, "Repeat should have wrapped back to Resume.");
        shell.OnKey("Escape", isDown: true);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
        shell.OnKey("Escape", isDown: true);

        Assert.AreEqual(GameState.Playing, shell.States.Current, "A held Escape must not pause again.");
    }

    [TestMethod]
    public void ModalScreen_SuppressesGameInputAndReleasesHeldKeys()
    {
        var (shell, game) = CreatePlayingShell();
        shell.OnFrame(0);
        shell.OnKey("KeyW", isDown: true);

        Press(shell, "Escape");
        shell.OnKey("KeyA", isDown: true);
        shell.OnKey("KeyW", isDown: false);

        Assert.IsEmpty(shell.Snapshot().HeldKeys);
        Press(shell, "Escape");
        shell.OnFrame(StepMs);
        Assert.IsEmpty(game.Updates[^1].Input.Held);
        Assert.IsEmpty(game.Updates[^1].Input.Pressed);
    }

    [TestMethod]
    public void MainMenu_SuppressesGameInput()
    {
        var (shell, _) = CreateShell();

        shell.OnKey("KeyW", isDown: true);

        Assert.IsEmpty(shell.Snapshot().HeldKeys);
    }

    [TestMethod]
    public void Playing_ForwardsKeysToGame()
    {
        var (shell, game) = CreatePlayingShell();
        shell.OnFrame(0);

        shell.OnKey("KeyW", isDown: true);
        shell.OnFrame(StepMs);
        shell.OnKey("KeyW", isDown: false);
        shell.OnFrame(2 * StepMs);

        Assert.IsTrue(game.Updates[0].Input.WasPressed("KeyW"));
        Assert.IsFalse(game.Updates[1].Input.IsHeld("KeyW"));
    }

    [TestMethod]
    public void FocusLost_WhilePlaying_PausesAndReleasesKeys()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnKey("KeyW", isDown: true);

        shell.OnFocusLost();

        Assert.AreEqual(GameState.Paused, shell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.PauseScreenId }, ScreenIds(shell));
        Assert.IsEmpty(shell.Snapshot().HeldKeys);
    }

    [TestMethod]
    public void FocusLost_OutsidePlaying_ChangesNothing()
    {
        var (menuShell, _) = CreateShell();
        var (pausedShell, _) = CreatePlayingShell();
        Press(pausedShell, "Escape");

        menuShell.OnFocusLost();
        pausedShell.OnFocusLost();

        Assert.AreEqual(GameState.MainMenu, menuShell.States.Current);
        Assert.AreEqual(GameState.Paused, pausedShell.States.Current);
        CollectionAssert.AreEqual(new[] { GameShell.PauseScreenId }, ScreenIds(pausedShell), "No second pause screen.");
    }

    [TestMethod]
    public void FocusLost_ForgetsKeysDownSoNextPressIsNotARepeat()
    {
        var (shell, _) = CreatePlayingShell();
        shell.OnKey("Escape", isDown: true);
        shell.OnFocusLost();

        // The keyup of the first Escape was lost with the focus; the next press must still count.
        shell.OnKey("Escape", isDown: true);

        Assert.AreEqual(GameState.Playing, shell.States.Current);
    }

    [TestMethod]
    public void PauseAndResume_DoNotChangeSimulationResults()
    {
        var (straight, straightGame) = CreatePlayingShell();
        var (paused, pausedGame) = CreatePlayingShell();

        // Same inputs at the same ticks; the second run pauses for a long time in the middle.
        Drive(straight, pauseAtTick: null);
        Drive(paused, pauseAtTick: 3);

        Assert.AreEqual(straight.Loop.Tick, paused.Loop.Tick);
        Assert.HasCount(straightGame.Updates.Count, pausedGame.Updates);
        for (var i = 0; i < straightGame.Updates.Count; i++)
        {
            var (a, b) = (straightGame.Updates[i], pausedGame.Updates[i]);
            Assert.AreEqual(a.Time, b.Time);
            CollectionAssert.AreEquivalent(a.Input.Held.ToArray(), b.Input.Held.ToArray(), $"Held keys at tick {i}");
            CollectionAssert.AreEquivalent(a.Input.Pressed.ToArray(), b.Input.Pressed.ToArray(), $"Pressed keys at tick {i}");
        }
    }

    // Runs 8 ticks, holding KeyW during ticks 1-2 and KeyD during ticks 5-6.
    private static void Drive(GameShell shell, int? pauseAtTick)
    {
        var time = 0.0;
        shell.OnFrame(time);
        for (var tick = 0; tick < 8; tick++)
        {
            if (tick == pauseAtTick)
            {
                Press(shell, "Escape");
                for (var i = 0; i < 20; i++)
                {
                    time += 3 * StepMs;
                    shell.OnFrame(time);
                }

                Press(shell, "Escape");
            }

            switch (tick)
            {
                case 1: shell.OnKey("KeyW", isDown: true); break;
                case 3: shell.OnKey("KeyW", isDown: false); break;
                case 5: shell.OnKey("KeyD", isDown: true); break;
                case 7: shell.OnKey("KeyD", isDown: false); break;
            }

            time += StepMs;
            shell.OnFrame(time);
        }
    }

    [TestMethod]
    public void Transitions_AreObservable()
    {
        var (shell, _) = CreateShell(start: false);
        var transitions = new List<GameStateTransition>();
        shell.States.Transitioned += transitions.Add;

        shell.Start();
        Press(shell, "Enter");
        Press(shell, "KeyP");

        CollectionAssert.AreEqual(
            new[]
            {
                new GameStateTransition(GameState.Boot, GameState.MainMenu),
                new GameStateTransition(GameState.MainMenu, GameState.Playing),
                new GameStateTransition(GameState.Playing, GameState.Paused),
            },
            transitions);
    }

    [TestMethod]
    public void Snapshot_ReportsStateScreensAndFocus()
    {
        var (shell, _) = CreatePlayingShell();
        Press(shell, "Escape");
        Press(shell, "ArrowDown");

        var snapshot = shell.Snapshot();

        Assert.AreEqual(GameState.Paused, snapshot.GameState);
        CollectionAssert.AreEqual(new[] { GameShell.PauseScreenId }, snapshot.Screens.ToArray());
        Assert.AreEqual(GameShell.MainMenuItemId, snapshot.FocusedItem);
    }

    [TestMethod]
    public void Snapshot_WhilePlaying_HasNoScreensOrFocus()
    {
        var (shell, _) = CreatePlayingShell();

        var snapshot = shell.Snapshot();

        Assert.IsEmpty(snapshot.Screens);
        Assert.IsNull(snapshot.FocusedItem);
    }

    [TestMethod]
    public void UiUpdates_ArePushedOnlyWhenTheScreenChanges()
    {
        var (shell, _) = CreateShell();

        Assert.IsTrue(shell.TryTakeUiUpdate(out var menu));
        Assert.AreEqual(GameShell.MainMenuScreenId, ScreenJson.Deserialize(menu)?.Id);
        shell.OnFrame(0);
        Assert.IsFalse(shell.TryTakeUiUpdate(out _));

        Press(shell, "Enter");

        Assert.IsTrue(shell.TryTakeUiUpdate(out var closed));
        Assert.AreEqual("null", closed);
    }

    [TestMethod]
    public void OnKey_ReportsWhichKeysTheShellConsumed()
    {
        var (shell, _) = CreateShell();

        Assert.IsTrue(shell.OnKey("Tab", isDown: true), "Screen navigation on the menu");
        Assert.IsTrue(shell.OnKey("Tab", isDown: false));
        Assert.IsFalse(shell.OnKey("KeyW", isDown: true), "Unmapped key on the menu");
        Assert.IsFalse(shell.OnKey("KeyW", isDown: false));
        Assert.IsTrue(shell.OnKey("Enter", isDown: true), "Confirm starts free play");

        Assert.IsFalse(shell.OnKey("Enter", isDown: false), "Released while playing: a game key");
        Assert.IsFalse(shell.OnKey("Space", isDown: true), "Game key while playing");
        Assert.IsTrue(shell.OnKey("KeyP", isDown: true), "Pause key while playing");
    }

    [TestMethod]
    public void FrameRateKey_TogglesReadoutInEveryStateWithoutReachingTheGame()
    {
        var (shell, _) = CreateShell();

        Assert.IsTrue(shell.OnKey(GameShell.FrameRateKey, isDown: true));
        Assert.IsTrue(shell.ShowFrameRate);
        Assert.IsTrue(shell.OnKey(GameShell.FrameRateKey, isDown: true), "Auto-repeat");
        Assert.IsTrue(shell.ShowFrameRate, "A held key toggles only once.");
        Assert.IsTrue(shell.OnKey(GameShell.FrameRateKey, isDown: false));

        Press(shell, "Enter");
        shell.OnKey(GameShell.FrameRateKey, isDown: true);

        Assert.IsFalse(shell.ShowFrameRate);
        Assert.AreEqual(GameState.Playing, shell.States.Current);
        Assert.IsEmpty(shell.Snapshot().HeldKeys);
    }

    [TestMethod]
    public void FrameRateUpdates_ArePushedOnlyWhenTheTextChanges()
    {
        var (shell, _) = CreateShell();
        Assert.IsFalse(shell.TryTakeFrameRateUpdate(out _), "Hidden at start: nothing to push.");

        Press(shell, GameShell.FrameRateKey);
        Assert.IsTrue(shell.TryTakeFrameRateUpdate(out var placeholder));
        Assert.AreEqual("-- FPS", placeholder);

        for (var i = 0; i <= 30; i++)
        {
            shell.OnFrame(i * 1000.0 / 60);
        }

        Assert.IsTrue(shell.TryTakeFrameRateUpdate(out var measured));
        Assert.AreEqual("60 FPS", measured);
        Assert.IsFalse(shell.TryTakeFrameRateUpdate(out _));

        Press(shell, GameShell.FrameRateKey);
        Assert.IsTrue(shell.TryTakeFrameRateUpdate(out var hidden));
        Assert.AreEqual(string.Empty, hidden);
    }

    [TestMethod]
    public void Snapshot_ReportsFrameRate()
    {
        var (shell, _) = CreateShell();
        Press(shell, GameShell.FrameRateKey);
        for (var i = 0; i <= 30; i++)
        {
            shell.OnFrame(i * 1000.0 / 60);
        }

        var snapshot = shell.Snapshot();

        Assert.IsTrue(snapshot.ShowFrameRate);
        Assert.AreEqual(60, snapshot.FramesPerSecond, 1e-6);
    }

    [TestMethod]
    public void OnKey_RejectsEmptyCodes()
    {
        var (shell, _) = CreateShell();

        Assert.Throws<ArgumentException>(() => shell.OnKey("", isDown: true));
    }
}
