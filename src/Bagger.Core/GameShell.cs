using System.Diagnostics.CodeAnalysis;
using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core;

/// <summary>
/// The application around the simulation: owns the <see cref="GameLoop"/>, the
/// <see cref="GameStateMachine"/> and the <see cref="ScreenStack"/>, routes keyboard input either to the
/// open screen or to the game, and defines the main-menu, pause and settings screens. All their texts
/// come from the translation tables of the current <see cref="PlayerSettings"/>; when a setting changes,
/// every open screen is rebuilt in the new language. Host-independent; the web host only forwards
/// browser events here.
/// </summary>
public sealed class GameShell
{
    /// <summary>Screen id of the main menu.</summary>
    public const string MainMenuScreenId = "main-menu";

    /// <summary>Screen id of the pause screen.</summary>
    public const string PauseScreenId = "pause";

    /// <summary>Screen id of the settings screen.</summary>
    public const string SettingsScreenId = "settings";

    /// <summary>Main menu item that starts free play.</summary>
    public const string FreePlayItemId = "free-play";

    /// <summary>Pause screen item that resumes play.</summary>
    public const string ResumeItemId = "resume";

    /// <summary>Pause screen item that returns to the main menu.</summary>
    public const string MainMenuItemId = "main-menu";

    /// <summary>Main menu and pause screen item that opens the settings screen.</summary>
    public const string SettingsItemId = "settings";

    /// <summary>Settings item choosing the language.</summary>
    public const string LanguageItemId = "language";

    /// <summary>Settings item choosing the unit system.</summary>
    public const string UnitsItemId = "units";

    /// <summary>Settings item that closes the settings screen.</summary>
    public const string BackItemId = "back";

    /// <summary>Key that pauses while playing, in addition to <c>Escape</c>.</summary>
    public const string PauseKey = "KeyP";

    /// <summary>Key that shows or hides the frame-rate readout, in every state.</summary>
    public const string FrameRateKey = "F3";

    private readonly HashSet<string> _keysDown = new(StringComparer.Ordinal);
    private readonly UiPresenter _presenter;
    private readonly FrameRateCounter _frameRate = new();
    private static readonly UnitSystem[] UnitSystemChoices = [UnitSystem.Metric, UnitSystem.Imperial];

    private string _lastFrameRateText = string.Empty;
    private PageText? _lastPageText;

    /// <summary>Creates a shell in <see cref="GameState.Boot"/>; call <see cref="Start"/> to show the main menu.</summary>
    /// <param name="game">The game the loop drives.</param>
    /// <param name="graphics">Where the game renders.</param>
    /// <param name="timestep">Simulation step; defaults to 60 Hz.</param>
    /// <param name="settings">The player's settings; defaults to English and metric.</param>
    public GameShell(IGame game, IGraphicsDevice graphics, FixedTimestep? timestep = null, PlayerSettings? settings = null)
    {
        Loop = new GameLoop(game, graphics, timestep) { IsSimulating = false };
        _presenter = new UiPresenter(Screens);
        Settings = settings ?? new PlayerSettings(Translations.FallbackLanguage, UnitSystem.Metric);
        Locale = new Localizer(Settings.Language, Settings.UnitSystem);
        States.Transitioned += transition => Loop.IsSimulating = transition.To == GameState.Playing;
        Settings.Changed += OnSettingsChanged;
    }

    /// <summary>The loop driving the game. It only simulates while <see cref="GameState.Playing"/>.</summary>
    public GameLoop Loop { get; }

    /// <summary>The top-level game state.</summary>
    public GameStateMachine States { get; } = new();

    /// <summary>The open screens.</summary>
    public ScreenStack Screens { get; } = new();

    /// <summary>The player's language and unit system; changes apply immediately to every open screen.</summary>
    public PlayerSettings Settings { get; }

    /// <summary>Texts, numbers and quantities in the current <see cref="Settings"/>.</summary>
    public Localizer Locale { get; private set; }

    /// <summary>Whether the frame-rate readout is shown; toggled with <see cref="FrameRateKey"/>.</summary>
    public bool ShowFrameRate { get; private set; }

    /// <summary>Leaves <see cref="GameState.Boot"/> and opens the main menu.</summary>
    public void Start()
    {
        States.TransitionTo(GameState.MainMenu);
        Screens.Push(CreateMainMenu());
    }

    /// <summary>Handles one display frame (see <see cref="GameLoop.OnFrame"/>).</summary>
    public void OnFrame(double timestampMs)
    {
        _frameRate.AddFrame(timestampMs);
        Loop.OnFrame(timestampMs);
    }

    /// <summary>
    /// Handles a key event (<c>KeyboardEvent.code</c>). <see cref="FrameRateKey"/> toggles the frame-rate
    /// readout in every state. While a modal screen is open, keys navigate it and never reach the game.
    /// While playing, <c>Escape</c> and <c>KeyP</c> pause; other keys go to the game.
    /// </summary>
    /// <returns>
    /// True when the shell consumed the key (screen navigation, pause, frame-rate toggle), so the host should
    /// suppress the browser's default action, e.g. clicking the focused button or moving the DOM focus.
    /// </returns>
    public bool OnKey(string code, bool isDown)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        var shift = _keysDown.Contains("ShiftLeft") || _keysDown.Contains("ShiftRight");
        if (!isDown)
        {
            _keysDown.Remove(code);
            if (code == FrameRateKey)
            {
                return true;
            }

            if (Screens.IsModalOpen)
            {
                return ScreenKeyMap.TryMap(code, shift, out _);
            }

            Loop.OnKey(code, isDown: false);
            return false;
        }

        // Browsers repeat keydown while a key is held; screens must tell repeats from presses.
        var isRepeat = !_keysDown.Add(code);
        if (code == FrameRateKey)
        {
            if (!isRepeat)
            {
                ShowFrameRate = !ShowFrameRate;
            }

            return true;
        }

        if (Screens.IsModalOpen)
        {
            if (!ScreenKeyMap.TryMap(code, shift, out var command))
            {
                return false;
            }

            if (!isRepeat || ScreenKeyMap.AllowsRepeat(command))
            {
                Screens.Handle(command);
            }

            return true;
        }

        if (States.Current == GameState.Playing && code is "Escape" or PauseKey)
        {
            if (!isRepeat)
            {
                Pause();
            }

            return true;
        }

        Loop.OnKey(code, isDown: true);
        return false;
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

    /// <summary>
    /// Returns the frame-rate readout text when it changed since the last call: e.g. <c>"60 FPS"</c>, or an
    /// empty string when the readout is hidden. The value changes at most once per averaging window.
    /// </summary>
    public bool TryTakeFrameRateUpdate([NotNullWhen(true)] out string? text)
    {
        var current = !ShowFrameRate ? string.Empty
            : _frameRate.FramesPerSecond > 0 ? Locale.Text.Format(TextKeys.FrameRate, ("fps", Locale.Numbers.Format(_frameRate.FramesPerSecond, 0)))
            : Locale.Text[TextKeys.FrameRateUnknown];
        if (current == _lastFrameRateText)
        {
            text = null;
            return false;
        }

        _lastFrameRateText = current;
        text = current;
        return true;
    }

    /// <summary>
    /// Returns the page's language and canvas label when they changed since the last call (the first call
    /// always returns them), so the host can update the document outside the screens.
    /// </summary>
    public bool TryTakePageUpdate([NotNullWhen(true)] out PageText? page)
    {
        var current = new PageText(Locale.Language, Locale.Text[TextKeys.CanvasLabel]);
        if (current == _lastPageText)
        {
            page = null;
            return false;
        }

        _lastPageText = current;
        page = current;
        return true;
    }

    /// <summary>Captures diagnostic state for tests and debugging.</summary>
    public EngineSnapshot Snapshot() => Loop.Snapshot() with
    {
        GameState = States.Current,
        Screens = [.. Screens.Screens.Select(screen => screen.Id)],
        FocusedItem = Screens.Top?.FocusedItem?.Id,
        ShowFrameRate = ShowFrameRate,
        FramesPerSecond = _frameRate.FramesPerSecond,
        Language = Settings.Language,
        UnitSystem = Settings.UnitSystem,
    };

    private void OnSettingsChanged(PlayerSettings settings)
    {
        Locale = new Localizer(settings.Language, settings.UnitSystem);
        Screens.ReplaceAll(Rebuild);
    }

    // Screens the shell does not define (none yet) are kept as they are.
    private Screen Rebuild(Screen screen) => screen.Id switch
    {
        MainMenuScreenId => CreateMainMenu(),
        PauseScreenId => CreatePauseScreen(),
        SettingsScreenId => CreateSettingsScreen(),
        _ => screen,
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

    private void OpenSettings() => Screens.Push(CreateSettingsScreen());

    private void CloseSettings() => Screens.Pop();

    private Screen CreateMainMenu() => new(
        MainMenuScreenId,
        Locale.Text[TextKeys.AppTitle],
        [
            new ButtonItem(FreePlayItemId, Locale.Text[TextKeys.FreePlay], StartFreePlay),
            new ButtonItem(SettingsItemId, Locale.Text[TextKeys.Settings], OpenSettings),
        ],
        onBack: static () => { }); // The root screen: there is nothing to go back to.

    private Screen CreatePauseScreen() => new(
        PauseScreenId,
        Locale.Text[TextKeys.PauseTitle],
        [
            new ButtonItem(ResumeItemId, Locale.Text[TextKeys.Resume], Resume),
            new ButtonItem(SettingsItemId, Locale.Text[TextKeys.Settings], OpenSettings),
            new ButtonItem(MainMenuItemId, Locale.Text[TextKeys.MainMenu], ReturnToMainMenu),
        ],
        onBack: Resume);

    // Each language is listed in its own name, so players find theirs whatever is selected.
    private Screen CreateSettingsScreen()
    {
        var languages = Translations.SupportedLanguages;
        var text = Locale.Text;
        return new(
            SettingsScreenId,
            text[TextKeys.SettingsTitle],
            [
                new OptionGroupItem(
                    LanguageItemId,
                    text[TextKeys.Language],
                    [.. languages.Select(language => Translations.For(language)[TextKeys.LanguageName])],
                    selected: IndexOf(languages, Settings.Language),
                    onChanged: index => Settings.Language = languages[index]),
                new OptionGroupItem(
                    UnitsItemId,
                    text[TextKeys.Units],
                    [text[TextKeys.UnitsMetric], text[TextKeys.UnitsImperial]],
                    selected: Array.IndexOf(UnitSystemChoices, Settings.UnitSystem),
                    onChanged: index => Settings.UnitSystem = UnitSystemChoices[index]),
                new ButtonItem(BackItemId, text[TextKeys.Back], CloseSettings),
            ]);
    }

    private static int IndexOf(IReadOnlyList<string> values, string value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == value)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"'{value}' is not in the list.");
    }
}

/// <summary>Document-level texts outside the screens.</summary>
/// <param name="Language">Language code for the page's <c>lang</c> attribute.</param>
/// <param name="CanvasLabel">Accessible name of the game canvas.</param>
public sealed record PageText(string Language, string CanvasLabel);
