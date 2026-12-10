using System.Diagnostics.CodeAnalysis;
using Bagger.Core.Audio;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Hud;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.Simulation;
using Bagger.Core.Soil;
using Bagger.Core.States;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core;

/// <summary>
/// The application around the simulation: owns the <see cref="GameLoop"/>, the
/// <see cref="GameStateMachine"/> and the <see cref="ScreenStack"/>, routes keyboard and gamepad input either to the
/// open screen or to the game, and defines the main-menu, pause, settings and garage screens. All their texts
/// come from the translation tables of the current <see cref="PlayerSettings"/>; when a setting changes,
/// every open screen is rebuilt in the new language. Confirming a screen item plays the <see cref="MenuSounds"/> click;
/// the settings' volume applies to the <see cref="Sound"/> at once, and changing a volume plays the click as a preview.
/// Host-independent; the web host only forwards browser events here. Next to the screens it presents two non-modal
/// layers: the HUD with the machine's values and the key help panel generated from the active device's bindings; both
/// are hidden while a modal screen is open.
/// The last device that produced input (keyboard, gamepad or touch screen) is the <see cref="ActiveDevice"/>; while it is
/// the touch screen, on-screen <see cref="TouchControls"/> replace the key help. A phone or tablet held upright gets a
/// screen asking to turn it sideways (see <see cref="OnViewportChanged"/>).
/// </summary>
public sealed class GameShell
{
    /// <summary>Screen id of the main menu.</summary>
    public const string MainMenuScreenId = "main-menu";

    /// <summary>Screen id of the pause screen.</summary>
    public const string PauseScreenId = "pause";

    /// <summary>Screen id of the settings screen.</summary>
    public const string SettingsScreenId = "settings";

    /// <summary>Main menu note that shows the game's version.</summary>
    public const string VersionItemId = "version";

    /// <summary>Main menu item that starts free play.</summary>
    public const string FreePlayItemId = "free-play";

    /// <summary>Pause screen item that resumes play.</summary>
    public const string ResumeItemId = "resume";

    /// <summary>Pause screen item that returns to the main menu.</summary>
    public const string MainMenuItemId = "main-menu";

    /// <summary>Pause screen item that opens the level menu (only when there is a scene).</summary>
    public const string LevelsItemId = "levels";

    /// <summary>Screen id of the level menu; its items are the levels' ids (see <see cref="TestTerrains.Name"/>).</summary>
    public const string LevelsScreenId = "levels";

    /// <summary>Main menu and pause screen item that opens the settings screen.</summary>
    public const string SettingsItemId = "settings";

    /// <summary>
    /// Main menu and pause screen item that enters or leaves full screen; only there while the viewport offers it (see
    /// <see cref="Viewport.OffersFullscreen"/>).
    /// </summary>
    public const string FullscreenItemId = "fullscreen";

    /// <summary>Settings item choosing the language.</summary>
    public const string LanguageItemId = "language";

    /// <summary>Settings item choosing the unit system.</summary>
    public const string UnitsItemId = "units";

    /// <summary>Settings slider for the master volume.</summary>
    public const string MasterVolumeItemId = "master-volume";

    /// <summary>Settings slider for the effects volume.</summary>
    public const string EffectsVolumeItemId = "effects-volume";

    /// <summary>Settings item turning all sound on or off.</summary>
    public const string SoundItemId = "sound";

    /// <summary>Settings item that closes the settings screen.</summary>
    public const string BackItemId = "back";

    /// <summary>Screen id of the garage, where the player configures and respawns the excavator.</summary>
    public const string GarageScreenId = "garage";

    /// <summary>Garage item choosing the undercarriage.</summary>
    public const string UndercarriageItemId = "undercarriage";

    /// <summary>Garage item choosing the tool.</summary>
    public const string ToolItemId = "tool";

    /// <summary>Garage item that respawns the excavator with the selection.</summary>
    public const string RespawnItemId = "respawn";

    /// <summary>Garage text item that explains why a respawn failed.</summary>
    public const string ErrorItemId = "error";

    /// <summary>Screen id of the hint shown while a phone or tablet is held upright.</summary>
    public const string RotateScreenId = "rotate";

    /// <summary>Rotate-hint note that says the game is played in landscape.</summary>
    public const string RotateTextItemId = "text";

    /// <summary>Key that shows or hides the frame-rate readout, in every state.</summary>
    public const string FrameRateKey = "F3";

    private readonly HashSet<string> _keysDown = new(StringComparer.Ordinal);
    private readonly UiPresenter _presenter;
    private readonly FrameRateCounter _frameRate = new();
    private readonly HudPresenter _hud = new();
    private readonly GamepadNavigation _navigation = new();
    private readonly List<NavigationCommand> _navigationCommands = new(4);
    private readonly KeyboardBindings _keyboardBindings;
    private GamepadBindings _gamepadBindings;
    private static readonly UnitSystem[] UnitSystemChoices = [UnitSystem.Metric, UnitSystem.Imperial];
    private static readonly Viewport DefaultViewport = new(1280, 720, 1, TouchScreen: false);

    private readonly GameScene? _scene;
    private readonly IGraphicsDevice _graphics;
    private readonly IDisplay _display;
    private readonly TouchControls _touch = new(TouchLayout.Create(DefaultViewport.Width, DefaultViewport.Height));
    private TouchView _lastTouchView;
    private (TouchLayout Layout, TouchMode Mode, Localizer Locale)? _lastTouchLayout;
    private Viewport _viewport = DefaultViewport;
    private string _lastFrameRateText = string.Empty;
    private PageText? _lastPageText;
    private double _lastFrameMs;
    private bool _keyHelpOn = true;
    private Localizer? _hudTextsLocale;
    private IInputBindings? _hudTextsBindings;
    private GamepadState _gamepad = GamepadState.Disconnected;

    // A menu click waiting for the end of the frame, so a click on a volume step and its preview play only once.
    private bool _menuClickPending;

    // The garage's pending choice (catalog indices) and the errors of the last failed respawn; kept here so
    // the screen survives a rebuild in another language.
    private int _garageUndercarriage;
    private int _garageTool;
    private IReadOnlyList<DefinitionError> _garageErrors = [];

    /// <summary>Creates a shell in <see cref="GameState.Boot"/>; call <see cref="Start"/> to show the main menu.</summary>
    /// <param name="game">The game the loop drives.</param>
    /// <param name="graphics">Where the game renders.</param>
    /// <param name="timestep">Simulation step; defaults to 60 Hz.</param>
    /// <param name="settings">The player's settings; defaults to English and metric.</param>
    /// <param name="scene">The excavator scene the garage configures (usually <paramref name="game"/>); without it there is no garage.</param>
    /// <param name="keyMap">
    /// Keys of the <see cref="ControlAction.Garage"/> and <see cref="ControlAction.Pause"/> actions; defaults to the
    /// scene's key map, or <see cref="KeyMap.Default"/> without a scene.
    /// </param>
    /// <param name="version">The game's version as players see it (see <see cref="BuildVersion.ToDisplay"/>); defaults to <see cref="BuildVersion.Unknown"/>.</param>
    /// <param name="audio">Where sound goes; defaults to <see cref="SilentAudioDevice"/> (no sound). Audio never affects the simulation.</param>
    /// <param name="gamepadMap">How the gamepad controls the game; defaults to <see cref="GamepadMap.Default"/>.</param>
    /// <param name="display">Enters and leaves full screen; defaults to <see cref="FixedDisplay"/> (no full screen).</param>
    public GameShell(IGame game, IGraphicsDevice graphics, FixedTimestep? timestep = null, PlayerSettings? settings = null, GameScene? scene = null, KeyMap? keyMap = null, string? version = null, IAudioDevice? audio = null, GamepadMap? gamepadMap = null, IDisplay? display = null)
    {
        _display = display ?? FixedDisplay.Instance;
        Sound = new SoundPlayer(audio ?? SilentAudioDevice.Instance, [.. MenuSounds.CreateClips(), .. MachineSounds.CreateClips()]);
        Screens.Feedback += OnScreenFeedback;
        Version = version ?? BuildVersion.Unknown;
        _scene = scene;
        _graphics = graphics;
        KeyMap = keyMap ?? scene?.KeyMap ?? KeyMap.Default;
        GamepadMap = gamepadMap ?? GamepadMap.Default;
        _keyboardBindings = new KeyboardBindings(KeyMap);
        _gamepadBindings = new GamepadBindings(GamepadMap);
        Loop = new GameLoop(game, graphics, timestep, KeyMap) { IsSimulating = false };
        _presenter = new UiPresenter(Screens);
        Settings = settings ?? new PlayerSettings(Translations.FallbackLanguage, UnitSystem.Metric);
        Locale = new Localizer(Settings.Language, Settings.UnitSystem);
        Sound.Volume = Settings.Volume;
        States.Transitioned += OnTransitioned;
        Settings.Changed += OnSettingsChanged;
    }

    /// <summary>The loop driving the game. It only simulates while <see cref="GameState.Playing"/>.</summary>
    public GameLoop Loop { get; }

    /// <summary>The top-level game state.</summary>
    public GameStateMachine States { get; } = new();

    /// <summary>The open screens.</summary>
    public ScreenStack Screens { get; } = new();

    /// <summary>Plays the game's sounds; output only, it never feeds back into the simulation.</summary>
    public SoundPlayer Sound { get; }

    /// <summary>The player's language, unit system and volume; changes apply immediately to every open screen and the sound.</summary>
    public PlayerSettings Settings { get; }

    /// <summary>Texts, numbers and quantities in the current <see cref="Settings"/>.</summary>
    public Localizer Locale { get; private set; }

    /// <summary>The game's version, shown in the main menu and the snapshot.</summary>
    public string Version { get; }

    /// <summary>The keys of every action; the shell handles garage, pause and key help, the loop the others.</summary>
    public KeyMap KeyMap { get; }

    /// <summary>The gamepad inputs of every action; the shell handles garage, pause and key help, the loop the others.</summary>
    public GamepadMap GamepadMap { get; }

    /// <summary>
    /// The device that last produced input: a key going down makes it the keyboard, a gamepad button going down or a
    /// stick or trigger leaving its dead zone the gamepad, and a finger touching the game the touch screen.
    /// Disconnecting the active gamepad makes it the keyboard.
    /// </summary>
    public InputDevice ActiveDevice { get; private set; } = InputDevice.Keyboard;

    /// <summary>Whether a gamepad with the standard mapping is connected (as of the last frame).</summary>
    public bool GamepadConnected => _gamepad.IsConnected;

    /// <summary>Which button names the connected gamepad shows (see <see cref="IdentifyGamepad"/>); the key help uses them.</summary>
    public GamepadStyle GamepadStyle => _gamepadBindings.Style;

    /// <summary>
    /// The bindings of the <see cref="ActiveDevice"/>, which the key help panel lists. The touch screen has no key help
    /// (its controls are labeled on screen), so it keeps the keyboard's.
    /// </summary>
    public IInputBindings ActiveBindings => ActiveDevice == InputDevice.Gamepad ? _gamepadBindings : _keyboardBindings;

    /// <summary>
    /// Whether the key help panel is shown: it is toggled on (as on first load) with the <see cref="ControlAction.KeyHelp"/>
    /// keys, the game is playing, no modal screen is open and the touch controls are not shown (the panel would cover the
    /// right joystick). Closing the screen brings it back in its toggled state.
    /// </summary>
    public bool KeyHelpVisible => _keyHelpOn && IsInPlay && ActiveDevice != InputDevice.Touch;

    /// <summary>The on-screen joysticks and buttons for touch screens.</summary>
    public TouchControls Touch => _touch;

    /// <summary>
    /// Whether the touch controls are shown: the touch screen is the <see cref="ActiveDevice"/>, the game is playing and no
    /// modal screen is open. A key or the gamepad hides them again.
    /// </summary>
    public bool TouchControlsVisible => ActiveDevice == InputDevice.Touch && IsInPlay;

    /// <summary>The browser window as last reported (see <see cref="OnViewportChanged"/>); 1280 × 720 until then.</summary>
    public Viewport Viewport => _viewport;

    /// <summary>
    /// What the <see cref="FullscreenItemId"/> button of the main menu and the pause screen does: null while it is absent
    /// (see <see cref="Viewport.OffersFullscreen"/>), true while it enters full screen, false while it leaves it.
    /// </summary>
    public bool? FullscreenButtonEnters => _viewport.OffersFullscreen ? !_viewport.Fullscreen : null;

    /// <summary>Whether the hint asking to turn the phone or tablet sideways is shown.</summary>
    public bool IsRotateHintShown => Screens.Screens.Any(screen => screen.Id == RotateScreenId);

    /// <summary>Whether the HUD is shown: there is a scene, the game is playing and no modal screen is open.</summary>
    public bool HudVisible => _scene is not null && IsInPlay;

    private bool IsInPlay => States.Current == GameState.Playing && !Screens.IsModalOpen;

    /// <summary>Whether the frame-rate readout is shown; toggled with <see cref="FrameRateKey"/>.</summary>
    public bool ShowFrameRate { get; private set; }

    /// <summary>True while the garage is open, also when another screen (e.g. pause) covers it.</summary>
    public bool IsGarageOpen => Screens.Screens.Any(screen => screen.Id == GarageScreenId);

    /// <summary>True when the garage can be opened: there is a scene, the game is playing and no modal screen is open.</summary>
    public bool CanOpenGarage => _scene is not null && States.Current == GameState.Playing && !Screens.IsModalOpen;

    /// <summary>Leaves <see cref="GameState.Boot"/> and opens the main menu.</summary>
    public void Start()
    {
        States.TransitionTo(GameState.MainMenu);
        Screens.Push(CreateMainMenu());
        UpdateRotateHint();
    }

    /// <summary>
    /// The browser window changed (hosts call it at start and on every resize or rotation): the drawing buffer renders at
    /// the capped pixel ratio (see <see cref="PixelRatio.Effective"/>), the touch controls are laid out for the new size
    /// (releasing every touch), and a touch screen held upright (see <see cref="Viewport.NeedsRotation"/>) pauses a running
    /// game and shows the <see cref="RotateScreenId"/> hint until it is turned sideways again. When the
    /// <see cref="FullscreenItemId"/> button appears, disappears or changes its label (rotation, pointer type, entering or
    /// leaving full screen, also with the browser's own gesture), the open main menu and pause screen are rebuilt;
    /// nothing else changes, so leaving full screen does not pause the game.
    /// </summary>
    public void OnViewportChanged(Viewport viewport)
    {
        var fullscreenButton = FullscreenButtonEnters;
        _graphics.PixelRatio = PixelRatio.Effective(viewport.DevicePixelRatio);
        var sized = viewport.Width > 0 && viewport.Height > 0 && float.IsFinite(viewport.Width) && float.IsFinite(viewport.Height);
        if (sized && (viewport.Width != _touch.Layout.Width || viewport.Height != _touch.Layout.Height))
        {
            _touch.SetLayout(TouchLayout.Create(viewport.Width, viewport.Height));
        }

        _viewport = viewport;
        if (FullscreenButtonEnters != fullscreenButton)
        {
            Screens.ReplaceAll(screen => screen.Id is MainMenuScreenId or PauseScreenId ? Rebuild(screen) : screen);
        }

        UpdateRotateHint();
    }

    /// <summary>
    /// Tells the shell which gamepad is connected, by its browser id (<c>Gamepad.id</c>; empty when none), so the key
    /// help names its buttons as printed on it (see <see cref="GamepadStyles.FromId"/>). Hosts call it when the id changes.
    /// </summary>
    public void IdentifyGamepad(string? id)
    {
        var style = GamepadStyles.FromId(id);
        if (style != _gamepadBindings.Style)
        {
            _gamepadBindings = new GamepadBindings(GamepadMap, style);
        }
    }

    /// <summary>Handles one display frame without a gamepad or touches (see <see cref="OnFrame(double, GamepadState, ReadOnlySpan{PointerInput})"/>).</summary>
    public void OnFrame(double timestampMs) => OnFrame(timestampMs, GamepadState.Disconnected, []);

    /// <summary>Handles one display frame without touches (see <see cref="OnFrame(double, GamepadState, ReadOnlySpan{PointerInput})"/>).</summary>
    public void OnFrame(double timestampMs, GamepadState gamepad) => OnFrame(timestampMs, gamepad, []);

    /// <summary>
    /// Handles one display frame (see <see cref="GameLoop.OnFrame"/>) with this frame's reading of the gamepad
    /// (<see cref="GamepadState.Disconnected"/> when there is none). While a modal screen is open, the gamepad navigates
    /// it (see <see cref="GamepadNavigation"/>; the <see cref="ControlAction.Garage"/> inputs also close the garage) and
    /// never reaches the game. While playing, the <see cref="ControlAction.Pause"/> inputs pause, the
    /// <see cref="ControlAction.Garage"/> inputs open the garage, the <see cref="ControlAction.KeyHelp"/> inputs show or
    /// hide the key help, and the gamepad's actions go to the game, merged with the keyboard's. The
    /// <paramref name="pointers"/> since the last frame work the <see cref="Touch"/> controls while they are shown (their
    /// pause and garage buttons act like the gamepad's), and a finger touching the game makes the touch screen the
    /// <see cref="ActiveDevice"/>, which shows them; the touch that reveals them controls nothing. While the simulation is
    /// stopped (menus, pause), game events raised by the menus are delivered at the end of the frame instead of a tick.
    /// The frame's sounds (at most one menu click, also when an item was confirmed and a volume changed, and the machine's
    /// voices while playing or paused, see <see cref="MachineAudio.AddVoices"/>) go to the audio device last, in one call.
    /// </summary>
    public void OnFrame(double timestampMs, GamepadState gamepad, ReadOnlySpan<PointerInput> pointers)
    {
        ArgumentNullException.ThrowIfNull(gamepad);
        var gamepadActions = HandleGamepad(gamepad, timestampMs);
        var touchActions = HandleTouch(pointers);
        Loop.SetActions(IsInPlay ? ActionFrame.Merge(gamepadActions, touchActions) : ActionFrame.None);
        _lastFrameMs = timestampMs;
        _frameRate.AddFrame(timestampMs);
        Loop.OnFrame(timestampMs);
        if (!Loop.IsSimulating)
        {
            _scene?.World.DeliverEvents();
        }

        if (_menuClickPending)
        {
            _menuClickPending = false;
            Sound.PlayOneShot(MenuSounds.ClickClipId);
        }

        AddMachineVoices();
        Sound.EndFrame();
    }

    /// <summary>
    /// Handles a key event (<c>KeyboardEvent.code</c>). <see cref="FrameRateKey"/> toggles the frame-rate
    /// readout in every state. While a modal screen is open, keys navigate it and never reach the game, so every
    /// vehicle action is ignored (the <see cref="ControlAction.Garage"/> keys also close the garage). While playing,
    /// the <see cref="ControlAction.Pause"/> keys pause, the <see cref="ControlAction.Garage"/> keys open the garage,
    /// the <see cref="ControlAction.KeyHelp"/> keys show or hide the key help, and other keys go to the game.
    /// </summary>
    /// <returns>
    /// True when the shell consumed the key (screen navigation, pause, frame-rate or key help toggle), so the host should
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
        ActiveDevice = InputDevice.Keyboard;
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
            if (KeyMap.IsBound(ControlAction.Garage, code) && Screens.Top?.Id == GarageScreenId)
            {
                if (!isRepeat)
                {
                    Screens.Pop();
                }

                return true;
            }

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

        if (States.Current == GameState.Playing && KeyMap.IsBound(ControlAction.Pause, code))
        {
            if (!isRepeat)
            {
                Pause();
            }

            return true;
        }

        if (States.Current == GameState.Playing && KeyMap.IsBound(ControlAction.KeyHelp, code))
        {
            if (!isRepeat)
            {
                _keyHelpOn = !_keyHelpOn;
            }

            return true;
        }

        if (KeyMap.IsBound(ControlAction.Garage, code) && CanOpenGarage)
        {
            if (!isRepeat)
            {
                OpenGarage();
            }

            return true;
        }

        Loop.OnKey(code, isDown: true);
        return false;
    }

    /// <summary>
    /// Opens the garage with the current configuration preselected (the corner button and the <see cref="ControlAction.Garage"/> keys).
    /// Held game keys are released. Returns false when the garage cannot open (see <see cref="CanOpenGarage"/>).
    /// </summary>
    public bool OpenGarage()
    {
        if (!CanOpenGarage)
        {
            return false;
        }

        var scene = _scene!;
        var selection = scene.Selection;
        _garageUndercarriage = IndexOfPart(scene.Catalog.Undercarriages, selection.UndercarriageId);
        _garageTool = IndexOfPart(scene.Catalog.Tools, selection.ToolId);
        _garageErrors = [];
        Loop.ReleaseKeys();
        Screens.Push(CreateGarageScreen());
        return true;
    }

    /// <summary>
    /// The window lost focus or the page became hidden: releases all held keys and pauses while playing,
    /// so the excavator never keeps moving unattended.
    /// </summary>
    public void OnFocusLost()
    {
        _keysDown.Clear();
        Loop.ReleaseKeys();
        _touch.ReleaseAll();
        if (States.Current == GameState.Playing)
        {
            Pause();
        }
    }

    /// <summary>Activates an item clicked or tapped on screen <paramref name="screenId"/> (see <see cref="ScreenStack.Activate"/>).</summary>
    public void ActivateItem(string screenId, string itemId, int option = -1) => Screens.Activate(screenId, itemId, option);

    /// <summary>Focuses an item the mouse moved onto on screen <paramref name="screenId"/> (see <see cref="ScreenStack.FocusItem"/>).</summary>
    public void FocusItem(string screenId, string itemId) => Screens.FocusItem(screenId, itemId);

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
    /// Returns what the HUD and the key help panel show when it changed since the last call (see
    /// <see cref="HudPresenter"/>: speed changes at most every <see cref="HudPresenter.GaugeIntervalMs"/> of frame time).
    /// </summary>
    public bool TryTakeHudUpdate([NotNullWhen(true)] out HudModel? hud)
    {
        var current = !HudVisible ? HudModel.Hidden with { KeyHelpVisible = KeyHelpVisible }
            : HudModel.Create(
                Locale,
                _scene!.Excavator.Definition.Tool.NameKey,
                fill: null, // Tools carry no soil before digging (#6).
                _scene.Excavator.Drive.Speed,
                _scene.CameraMode,
                KeyHelpVisible);
        return _hud.TryTakeUpdate(current, _lastFrameMs, out hud);
    }

    /// <summary>
    /// Returns the serialized <see cref="HudTexts"/> (HUD labels and key help panel) when the language or the active
    /// device changed since the last call; the first call always returns them.
    /// </summary>
    public bool TryTakeHudTextsUpdate([NotNullWhen(true)] out string? json)
    {
        var bindings = ActiveBindings;
        if (ReferenceEquals(_hudTextsLocale, Locale) && ReferenceEquals(_hudTextsBindings, bindings))
        {
            json = null;
            return false;
        }

        _hudTextsLocale = Locale;
        _hudTextsBindings = bindings;
        json = HudJson.Serialize(HudTexts.Create(Locale.Text, bindings));
        return true;
    }

    /// <summary>
    /// Returns the touch controls' layout and labels (see <see cref="TouchJson"/>) when the viewport, the language or the
    /// <see cref="TouchMode"/> changed since the last call; the first call always returns them.
    /// </summary>
    public bool TryTakeTouchLayoutUpdate([NotNullWhen(true)] out string? json)
    {
        var current = (_touch.Layout, _touch.Mode, Locale);
        if (_lastTouchLayout is { } last && ReferenceEquals(last.Layout, current.Layout) && last.Mode == current.Mode && ReferenceEquals(last.Locale, current.Locale))
        {
            json = null;
            return false;
        }

        _lastTouchLayout = current;
        json = TouchJson.Serialize(TouchLayoutView.Create(_touch.Layout, _touch.Mode, Locale.Text));
        return true;
    }

    /// <summary>Returns whether the touch controls are shown, their knobs and held controls when any of it changed since the last call.</summary>
    public bool TryTakeTouchUpdate(out TouchView view)
    {
        view = TouchView.Of(_touch, TouchControlsVisible);
        if (view == _lastTouchView)
        {
            return false;
        }

        _lastTouchView = view;
        return true;
    }

    /// <summary>
    /// Returns the page's language and canvas label when they changed since the last call (the first call
    /// always returns them), so the host can update the document outside the screens. The corner garage button is hidden
    /// while the touch controls (which have their own) are shown.
    /// </summary>
    public bool TryTakePageUpdate([NotNullWhen(true)] out PageText? page)
    {
        var current = new PageText(Locale.Language, Locale.Text[TextKeys.CanvasLabel], Locale.Text[TextKeys.GarageButton], CanOpenGarage && !TouchControlsVisible);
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
        MenuOpen = IsGarageOpen,
        Excavator = _scene?.Snapshot(),
        CameraMode = _scene?.CameraMode,
        Camera = _scene is null ? null : CameraSnapshot.From(_scene.Camera),
        Shadow = _scene?.LastShadowPass is { } shadow ? ShadowSnapshot.From(shadow) : null,
        Version = Version,
        RecentEvents = _scene?.World.Events.GetRecent() ?? [],
        Level = _scene?.Level is { } level ? TestTerrains.Name(level) : null,
        SoilVolume = _scene?.Soil.TotalVolume,
        ToolFill = _scene?.Excavator.FillVolume,
        ToolCapacity = _scene?.Excavator.Definition.Tool.Capacity,
        ToolDepth = _scene?.Excavator.ToolDepth,
        IsCutting = _scene?.Excavator.IsCutting ?? false,
        ChunksRebuiltLastFrame = _scene?.ChunksRebuiltLastFrame ?? 0,
        KeyHelpVisible = KeyHelpVisible,
        Audio = Sound.Snapshot() with { EngineLoad = _scene?.MachineAudio.EngineLoad ?? 0 },
        ActiveInputDevice = ActiveDevice,
        GamepadConnected = GamepadConnected,
        GamepadStyle = GamepadStyle,
        TouchControlsVisible = TouchControlsVisible,
        TouchMode = _touch.Mode,
        PixelRatio = _graphics.PixelRatio,
        Display = new DisplaySnapshot(_viewport.FullscreenSupported, _viewport.Fullscreen),
    };

    /// <summary>A player-readable, translated description of why an excavator could not be assembled.</summary>
    public static string DescribeError(DefinitionError error, Translations text)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(text);
        return error.Problem switch
        {
            DefinitionProblem.MissingComponent => text.Format(TextKeys.GarageErrorMissing, ("component", text[ComponentNameKey(error.Component)])),
            DefinitionProblem.CouplerMismatch => text.Format(TextKeys.GarageErrorCoupler, ("tool", error.PartNameKey is { } key ? text[key] : error.PartId ?? string.Empty)),
            _ => text.Format(TextKeys.GarageErrorUnknownPart, ("part", error.PartId ?? string.Empty)),
        };
    }

    private static string ComponentNameKey(ComponentKind kind) => kind switch
    {
        ComponentKind.Undercarriage => TextKeys.PartUndercarriage,
        ComponentKind.UpperStructure => TextKeys.PartUpperStructure,
        ComponentKind.Boom => TextKeys.PartBoom,
        ComponentKind.Stick => TextKeys.PartStick,
        _ => TextKeys.PartTool,
    };

    // Screens first (navigation, closing the garage), else the shell's own actions; the rest goes to the game, which
    // gets nothing from the gamepad while a screen is open.
    private ActionFrame HandleGamepad(GamepadState gamepad, double timestampMs)
    {
        var previous = _gamepad;
        _gamepad = gamepad;
        if (GamepadMap.HasActivity(previous, gamepad))
        {
            ActiveDevice = InputDevice.Gamepad;
        }
        else if (!gamepad.IsConnected && ActiveDevice == InputDevice.Gamepad)
        {
            ActiveDevice = InputDevice.Keyboard;
        }

        var modal = Screens.IsModalOpen;
        _navigationCommands.Clear();
        _navigation.Update(previous, gamepad, timestampMs, modal, _navigationCommands);
        if (modal)
        {
            if (GamepadMap.WasPressed(ControlAction.Garage, previous, gamepad) && Screens.Top?.Id == GarageScreenId)
            {
                Screens.Pop();
            }
            else
            {
                foreach (var command in _navigationCommands)
                {
                    if (!Screens.IsModalOpen)
                    {
                        break;
                    }

                    Screens.Handle(command);
                }
            }
        }
        else if (States.Current == GameState.Playing)
        {
            if (GamepadMap.WasPressed(ControlAction.Pause, previous, gamepad))
            {
                Pause();
            }
            else if (GamepadMap.WasPressed(ControlAction.Garage, previous, gamepad))
            {
                OpenGarage();
            }
            else if (GamepadMap.WasPressed(ControlAction.KeyHelp, previous, gamepad))
            {
                _keyHelpOn = !_keyHelpOn;
            }
        }

        return IsInPlay ? GamepadMap.Read(previous, gamepad) : ActionFrame.None;
    }

    // Touches work the controls only while they are shown, so the touch that reveals them controls nothing. Their pause
    // and garage buttons are the shell's; the rest goes to the game. Hidden controls hold no touch.
    private ActionFrame HandleTouch(ReadOnlySpan<PointerInput> pointers)
    {
        foreach (ref readonly var pointer in pointers)
        {
            if (TouchControlsVisible)
            {
                _touch.Handle(pointer);
            }

            if (pointer is { Kind: PointerKind.Touch, Phase: PointerPhase.Down })
            {
                ActiveDevice = InputDevice.Touch;
            }
        }

        var actions = ActionFrame.None;
        if (TouchControlsVisible)
        {
            actions = _touch.Read();
            if (actions.WasPressed(ControlAction.Pause))
            {
                Pause();
            }
            else if (actions.WasPressed(ControlAction.Garage))
            {
                OpenGarage();
            }
        }

        if (!TouchControlsVisible)
        {
            _touch.ReleaseAll();
            return ActionFrame.None;
        }

        return actions;
    }

    // A touch screen held upright pauses a running game under the hint; turning it sideways closes the hint (the pause
    // screen stays, so play resumes only when the player wants). Not before the main menu exists.
    private void UpdateRotateHint()
    {
        if (States.Current == GameState.Boot)
        {
            return;
        }

        if (_viewport.NeedsRotation && !IsRotateHintShown)
        {
            if (States.Current == GameState.Playing)
            {
                Pause();
            }

            Screens.Push(CreateRotateScreen());
        }
        else if (!_viewport.NeedsRotation && Screens.Top?.Id == RotateScreenId)
        {
            Screens.Pop();
        }
    }

    // Nothing to choose: Back does nothing, and the hint closes when the device is turned.
    private Screen CreateRotateScreen() => new(
        RotateScreenId,
        Locale.Text[TextKeys.RotateTitle],
        [new NoteItem(RotateTextItemId, Locale.Text[TextKeys.RotateText])],
        onBack: static () => { });

    // The machine sounds while playing (also with the garage open, where it idles), idles quietly while paused and is
    // silent in the main menu. Every frame lists its voices anew, so none keeps sounding after a state change.
    private void AddMachineVoices()
    {
        if (_scene is not null && States.Current is GameState.Playing or GameState.Paused)
        {
            _scene.MachineAudio.AddVoices(Sound, _scene.Excavator, Loop.Alpha, paused: States.Current == GameState.Paused);
        }
    }

    // Only Playing simulates; every transition is also a game event of the scene's world.
    private void OnTransitioned(GameStateTransition transition)
    {
        Loop.IsSimulating = transition.To == GameState.Playing;
        _scene?.World.Events.Publish(new GameStateChanged(transition.From, transition.To));
    }

    private void OnScreenFeedback(ScreenFeedback feedback)
    {
        if (MenuSounds.ClipFor(feedback) is not null)
        {
            _menuClickPending = true;
        }
    }

    // A volume change is heard at once: the new gains and the preview go out with the next frame. Only a new language or
    // unit system needs a new locale (which also re-sends the HUD texts).
    private void OnSettingsChanged(PlayerSettings settings)
    {
        var previous = Sound.Volume;
        Sound.Volume = settings.Volume;
        if (previous.Master != settings.Volume.Master || previous.Effects != settings.Volume.Effects)
        {
            _menuClickPending = true;
        }

        if (Locale.Language != settings.Language || Locale.UnitSystem != settings.UnitSystem)
        {
            Locale = new Localizer(settings.Language, settings.UnitSystem);
        }

        Screens.ReplaceAll(Rebuild);
    }

    // Screens the shell does not define (none yet) are kept as they are.
    private Screen Rebuild(Screen screen) => screen.Id switch
    {
        MainMenuScreenId => CreateMainMenu(),
        PauseScreenId => CreatePauseScreen(),
        SettingsScreenId => CreateSettingsScreen(),
        GarageScreenId => CreateGarageScreen(),
        LevelsScreenId => CreateLevelsScreen(),
        RotateScreenId => CreateRotateScreen(),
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

    // Closes every screen, e.g. a garage under the pause screen.
    private void ReturnToMainMenu()
    {
        States.TransitionTo(GameState.MainMenu);
        while (Screens.Count > 0)
        {
            Screens.Pop();
        }

        Screens.Push(CreateMainMenu());
    }

    private void Respawn()
    {
        var scene = _scene!;
        var selection = new ExcavatorSelection(scene.Catalog.Undercarriages[_garageUndercarriage].Id, scene.Catalog.Tools[_garageTool].Id);
        if (scene.TryRespawn(selection, out var errors))
        {
            _garageErrors = [];
            Screens.Pop();
            return;
        }

        _garageErrors = errors;
        RebuildGarage();
    }

    private void SelectGarageUndercarriage(int index)
    {
        _garageUndercarriage = index;
        ClearGarageErrors();
    }

    private void SelectGarageTool(int index)
    {
        _garageTool = index;
        ClearGarageErrors();
    }

    // An error explains the last respawn; once the selection changes it no longer applies.
    private void ClearGarageErrors()
    {
        if (_garageErrors.Count > 0)
        {
            _garageErrors = [];
            RebuildGarage();
        }
    }

    private void RebuildGarage() => Screens.ReplaceAll(screen => screen.Id == GarageScreenId ? CreateGarageScreen() : screen);

    private void OpenSettings() => Screens.Push(CreateSettingsScreen());

    // The button runs inside the click, tap or key press that activated it, which the browser needs to grant full screen.
    // The new state comes back with the next viewport report, which updates the label.
    private void ToggleFullscreen()
    {
        if (_viewport.Fullscreen)
        {
            _display.ExitFullscreen();
        }
        else
        {
            _display.RequestFullscreen();
        }
    }

    private void AddFullscreenButton(List<ScreenItem> items)
    {
        if (FullscreenButtonEnters is { } enters)
        {
            items.Add(new ButtonItem(FullscreenItemId, Locale.Text[enters ? TextKeys.Fullscreen : TextKeys.ExitFullscreen], ToggleFullscreen));
        }
    }

    private void CloseSettings() => Screens.Pop();

    private Screen CreateMainMenu()
    {
        var items = new List<ScreenItem>
        {
            new ButtonItem(FreePlayItemId, Locale.Text[TextKeys.FreePlay], StartFreePlay),
            new ButtonItem(SettingsItemId, Locale.Text[TextKeys.Settings], OpenSettings),
        };
        AddFullscreenButton(items);
        items.Add(new NoteItem(VersionItemId, Locale.Text.Format(TextKeys.Version, ("version", Version))));
        return new(MainMenuScreenId, Locale.Text[TextKeys.AppTitle], items, onBack: static () => { }); // The root screen: there is nothing to go back to.
    }

    private Screen CreatePauseScreen()
    {
        var items = new List<ScreenItem> { new ButtonItem(ResumeItemId, Locale.Text[TextKeys.Resume], Resume) };
        if (_scene is not null)
        {
            items.Add(new ButtonItem(LevelsItemId, Locale.Text[TextKeys.Levels], OpenLevels));
        }

        items.Add(new ButtonItem(SettingsItemId, Locale.Text[TextKeys.Settings], OpenSettings));
        AddFullscreenButton(items);
        items.Add(new ButtonItem(MainMenuItemId, Locale.Text[TextKeys.MainMenu], ReturnToMainMenu));
        return new(PauseScreenId, Locale.Text[TextKeys.PauseTitle], items, onBack: Resume);
    }

    // One button per level, the loaded one focused; Back returns to the pause screen.
    private Screen CreateLevelsScreen()
    {
        var text = Locale.Text;
        var items = new List<ScreenItem>();
        foreach (var level in Enum.GetValues<TestTerrain>())
        {
            items.Add(new ButtonItem(TestTerrains.Name(level), text[TestTerrains.NameKey(level)], () => LoadLevel(level)));
        }

        items.Add(new ButtonItem(BackItemId, text[TextKeys.Back], () => Screens.Pop()));
        var screen = new Screen(LevelsScreenId, text[TextKeys.LevelsTitle], items);
        if (_scene!.Level is { } current)
        {
            screen.Focus(TestTerrains.Name(current));
        }

        return screen;
    }

    private void OpenLevels() => Screens.Push(CreateLevelsScreen());

    // Loads the level and goes straight back to playing it (closes the level menu and the pause screen).
    private void LoadLevel(TestTerrain level)
    {
        _scene!.LoadLevel(level);
        States.TransitionTo(GameState.Playing);
        while (Screens.Count > 0)
        {
            Screens.Pop();
        }
    }

    // Each language is listed in its own name, so players find theirs whatever is selected. The volume sliders step in
    // AudioVolume.StepPercent; muting keeps their values.
    private Screen CreateSettingsScreen()
    {
        var languages = Translations.SupportedLanguages;
        var text = Locale.Text;
        var volume = Settings.Volume;
        var volumeSteps = VolumeSteps();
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
                new SliderItem(
                    MasterVolumeItemId,
                    text[TextKeys.MasterVolume],
                    volumeSteps,
                    selected: volume.Master / AudioVolume.StepPercent,
                    onChanged: index => Settings.Volume = Settings.Volume with { Master = index * AudioVolume.StepPercent }),
                new SliderItem(
                    EffectsVolumeItemId,
                    text[TextKeys.EffectsVolume],
                    volumeSteps,
                    selected: volume.Effects / AudioVolume.StepPercent,
                    onChanged: index => Settings.Volume = Settings.Volume with { Effects = index * AudioVolume.StepPercent }),
                new OptionGroupItem(
                    SoundItemId,
                    text[TextKeys.Sound],
                    [text[TextKeys.On], text[TextKeys.Off]],
                    selected: volume.Muted ? 1 : 0,
                    onChanged: index => Settings.Volume = Settings.Volume with { Muted = index == 1 }),
                new ButtonItem(BackItemId, text[TextKeys.Back], CloseSettings),
            ]);
    }

    // "0%" to "100%" (or "0 %" … in German), formatted for the current language.
    private string[] VolumeSteps()
    {
        var steps = new string[(AudioVolume.MaxPercent / AudioVolume.StepPercent) + 1];
        for (var i = 0; i < steps.Length; i++)
        {
            steps[i] = Locale.Text.Format(TextKeys.VolumeValue, ("percent", Locale.Numbers.Format(i * AudioVolume.StepPercent, 0)));
        }

        return steps;
    }

    // Undercarriage and tool choices come from the catalog; tools show their capacity in the chosen units.
    private Screen CreateGarageScreen()
    {
        var catalog = _scene!.Catalog;
        var text = Locale.Text;
        var items = new List<ScreenItem>
        {
            new OptionGroupItem(
                UndercarriageItemId,
                text[TextKeys.GarageUndercarriage],
                [.. catalog.Undercarriages.Select(part => text[part.NameKey])],
                selected: _garageUndercarriage,
                onChanged: SelectGarageUndercarriage),
            new OptionGroupItem(
                ToolItemId,
                text[TextKeys.GarageTool],
                [.. catalog.Tools.Select(tool => text.Format(TextKeys.GarageToolOption, ("name", text[tool.NameKey]), ("capacity", Locale.Units.Volume(tool.Capacity))))],
                selected: _garageTool,
                onChanged: SelectGarageTool),
        };
        if (_garageErrors.Count > 0)
        {
            items.Add(new TextItem(ErrorItemId, string.Join(" ", _garageErrors.Select(error => DescribeError(error, text)))));
        }

        items.Add(new ButtonItem(RespawnItemId, text[TextKeys.GarageRespawn], Respawn));
        items.Add(new ButtonItem(BackItemId, text[TextKeys.Back], () => Screens.Pop()));
        return new(GarageScreenId, text[TextKeys.GarageTitle], items);
    }

    private static int IndexOfPart<T>(IReadOnlyList<T> parts, string id)
        where T : IExcavatorComponent
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Id == id)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"Part '{id}' is not in the catalog.");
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

/// <summary>Document-level texts and controls outside the screens.</summary>
/// <param name="Language">Language code for the page's <c>lang</c> attribute.</param>
/// <param name="CanvasLabel">Accessible name of the game canvas.</param>
/// <param name="GarageButtonLabel">Text of the corner button that opens the garage.</param>
/// <param name="ShowGarageButton">Whether that button is shown (only while the garage can open).</param>
public sealed record PageText(string Language, string CanvasLabel, string GarageButtonLabel, bool ShowGarageButton);
