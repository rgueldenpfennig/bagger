using System.Diagnostics.CodeAnalysis;
using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core;

/// <summary>
/// The application around the simulation: owns the <see cref="GameLoop"/>, the
/// <see cref="GameStateMachine"/> and the <see cref="ScreenStack"/>, routes keyboard input either to the
/// open screen or to the game, and defines the main-menu and pause screens. Host-independent; the web
/// host only forwards browser events here.
/// </summary>
public sealed class GameShell
{
    /// <summary>Screen id of the main menu.</summary>
    public const string MainMenuScreenId = "main-menu";

    /// <summary>Screen id of the pause screen.</summary>
    public const string PauseScreenId = "pause";

    /// <summary>Main menu item that starts free play.</summary>
    public const string FreePlayItemId = "free-play";

    /// <summary>Pause screen item that resumes play.</summary>
    public const string ResumeItemId = "resume";

    /// <summary>Pause screen item that returns to the main menu.</summary>
    public const string MainMenuItemId = "main-menu";

    /// <summary>Key that pauses while playing, in addition to <c>Escape</c>.</summary>
    public const string PauseKey = "KeyP";

    private readonly HashSet<string> _keysDown = new(StringComparer.Ordinal);
    private readonly UiPresenter _presenter;

    /// <summary>Creates a shell in <see cref="GameState.Boot"/>; call <see cref="Start"/> to show the main menu.</summary>
    public GameShell(IGame game, IGraphicsDevice graphics, FixedTimestep? timestep = null)
    {
        Loop = new GameLoop(game, graphics, timestep) { IsSimulating = false };
        _presenter = new UiPresenter(Screens);
        States.Transitioned += transition => Loop.IsSimulating = transition.To == GameState.Playing;
    }

    /// <summary>The loop driving the game. It only simulates while <see cref="GameState.Playing"/>.</summary>
    public GameLoop Loop { get; }

    /// <summary>The top-level game state.</summary>
    public GameStateMachine States { get; } = new();

    /// <summary>The open screens.</summary>
    public ScreenStack Screens { get; } = new();

    /// <summary>Leaves <see cref="GameState.Boot"/> and opens the main menu.</summary>
    public void Start()
    {
        States.TransitionTo(GameState.MainMenu);
        Screens.Push(CreateMainMenu());
    }

    /// <summary>Handles one display frame (see <see cref="GameLoop.OnFrame"/>).</summary>
    public void OnFrame(double timestampMs) => Loop.OnFrame(timestampMs);

    /// <summary>
    /// Handles a key event (<c>KeyboardEvent.code</c>). While a modal screen is open, keys navigate it and
    /// never reach the game. While playing, <c>Escape</c> and <c>KeyP</c> pause; other keys go to the game.
    /// </summary>
    public void OnKey(string code, bool isDown)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        if (!isDown)
        {
            _keysDown.Remove(code);
            if (!Screens.IsModalOpen)
            {
                Loop.OnKey(code, isDown: false);
            }

            return;
        }

        // Browsers repeat keydown while a key is held; screens must tell repeats from presses.
        var isRepeat = !_keysDown.Add(code);
        if (Screens.IsModalOpen)
        {
            var shift = _keysDown.Contains("ShiftLeft") || _keysDown.Contains("ShiftRight");
            if (ScreenKeyMap.TryMap(code, shift, out var command) && (!isRepeat || ScreenKeyMap.AllowsRepeat(command)))
            {
                Screens.Handle(command);
            }

            return;
        }

        if (States.Current == GameState.Playing && code is "Escape" or PauseKey)
        {
            if (!isRepeat)
            {
                Pause();
            }

            return;
        }

        Loop.OnKey(code, isDown: true);
    }

    /// <summary>
    /// The window lost focus or the page became hidden: releases all held keys and pauses while playing,
    /// so the excavator never keeps moving unattended.
    /// </summary>
    public void OnFocusLost()
    {
        _keysDown.Clear();
        Loop.ReleaseKeys();
        if (States.Current == GameState.Playing)
        {
            Pause();
        }
    }

    /// <summary>Activates an item clicked or tapped on screen <paramref name="screenId"/> (see <see cref="ScreenStack.Activate"/>).</summary>
    public void ActivateItem(string screenId, string itemId, int option = -1) => Screens.Activate(screenId, itemId, option);

    /// <summary>Returns the serialized top-screen model when it changed since the last call (see <see cref="UiPresenter"/>).</summary>
    public bool TryTakeUiUpdate([NotNullWhen(true)] out string? json) => _presenter.TryTakeUpdate(out json);

    /// <summary>Captures diagnostic state for tests and debugging.</summary>
    public EngineSnapshot Snapshot() => Loop.Snapshot() with
    {
        GameState = States.Current,
        Screens = [.. Screens.Screens.Select(screen => screen.Id)],
        FocusedItem = Screens.Top?.FocusedItem?.Id,
    };

    private void StartFreePlay()
    {
        States.TransitionTo(GameState.Playing);
        Screens.Pop();
    }

    private void Pause()
    {
        States.TransitionTo(GameState.Paused);
        Loop.ReleaseKeys();
        Screens.Push(CreatePauseScreen());
    }

    private void Resume()
    {
        States.TransitionTo(GameState.Playing);
        Screens.Pop();
    }

    private void ReturnToMainMenu()
    {
        States.TransitionTo(GameState.MainMenu);
        Screens.Pop();
        Screens.Push(CreateMainMenu());
    }

    private Screen CreateMainMenu() => new(
        MainMenuScreenId,
        "Bagger",
        [new ButtonItem(FreePlayItemId, "Free play", StartFreePlay)],
        onBack: static () => { }); // The root screen: there is nothing to go back to.

    private Screen CreatePauseScreen() => new(
        PauseScreenId,
        "Paused",
        [
            new ButtonItem(ResumeItemId, "Resume", Resume),
            new ButtonItem(MainMenuItemId, "Main menu", ReturnToMainMenu),
        ],
        onBack: Resume);
}
