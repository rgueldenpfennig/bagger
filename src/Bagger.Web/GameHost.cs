using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Bagger.Core;
using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Web.Interop;

namespace Bagger.Web;

/// <summary>
/// [JSExport] entry points called by wwwroot/main.js and wwwroot/ui.js. Deliberately thin: it forwards
/// browser events to <see cref="GameShell"/>, which holds all unit-testable logic, and pushes the screen
/// model to ui.js only when it changed.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class GameHost
{
    private static GameShell? _shell;
    private static WebGlGraphicsDevice? _graphics;
    private static WebAudioDevice? _audio;
    private static PointerInput[] _pointers = new PointerInput[16];

    private static GameShell Shell =>
        _shell ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    private static WebGlGraphicsDevice Graphics =>
        _graphics ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    /// <summary>
    /// Loads the player's settings (defaults from <paramref name="browserLanguages"/>, i.e.
    /// <c>navigator.languages</c>) and starts the game. Without WebGL2 it only shows a translated message
    /// and returns false.
    /// </summary>
    [JSExport]
    public static bool Start(string[] browserLanguages, bool webGl2Supported)
    {
        var store = new SettingsStore(new LocalStorageStore());
        var settings = store.Load(browserLanguages);
        if (!webGl2Supported)
        {
            UiInterop.SetStatus(Translations.For(settings.Language)[TextKeys.WebGl2Unsupported]);
            return false;
        }

        settings.Changed += store.Save;
        _graphics = new WebGlGraphicsDevice();
        var scene = new GameScene();
        var version = BuildVersion.ToDisplay(typeof(GameHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        _audio = new WebAudioDevice();
        _shell = new GameShell(scene, _graphics, settings: settings, scene: scene, version: version, audio: _audio, display: new BrowserDisplay());
        Shell.Start();
        PushUi();
        return true;
    }

    /// <summary>
    /// Called by main.js once per animation frame with the gamepad's reading from gamepad.js (empty when there is none;
    /// see <see cref="GamepadState.FromValues"/>) and the pointer events touch.js collected since the last frame (see
    /// <see cref="PointerInput.Decode"/>), so neither costs an extra interop call. <paramref name="gamepadId"/> is the
    /// pad's <c>Gamepad.id</c> when it changed since the last frame (empty once it is gone), else null.
    /// </summary>
    [JSExport]
    public static void OnFrame(
        double timestampMs,
        [JSMarshalAs<JSType.Array<JSType.Number>>] double[] gamepad,
        string? gamepadId,
        [JSMarshalAs<JSType.Array<JSType.Number>>] double[] pointers)
    {
        if (gamepadId is not null)
        {
            Shell.IdentifyGamepad(gamepadId);
        }

        var count = pointers.Length / PointerInput.ValuesPerEvent;
        if (_pointers.Length < count)
        {
            _pointers = new PointerInput[Math.Max(count, _pointers.Length * 2)];
        }

        count = PointerInput.Decode(pointers, _pointers);
        Shell.OnFrame(timestampMs, GamepadState.FromValues(gamepad), _pointers.AsSpan(0, count));
        PushUi();
    }

    /// <summary>
    /// Called by main.js at start and whenever the window is resized or rotated or the page enters or leaves full screen:
    /// its size in CSS pixels, the <c>devicePixelRatio</c>, whether the primary pointer is a finger
    /// (<c>pointer: coarse</c>), whether the browser supports full screen and whether the page is in it.
    /// </summary>
    [JSExport]
    public static void OnViewport(double width, double height, double devicePixelRatio, bool touchScreen, bool fullscreenSupported, bool fullscreen)
    {
        Shell.OnViewportChanged(new Viewport((float)width, (float)height, devicePixelRatio, touchScreen, fullscreenSupported, fullscreen));
        PushUi();
    }

    /// <summary>Returns true when the game consumed the key, so main.js suppresses the browser's default action.</summary>
    [JSExport]
    public static bool OnKey(string code, bool isDown)
    {
        var handled = Shell.OnKey(code, isDown);
        PushUi();
        return handled;
    }

    /// <summary>Called when the window loses focus or the page becomes hidden.</summary>
    [JSExport]
    public static void OnFocusLost()
    {
        Shell.OnFocusLost();
        PushUi();
    }

    /// <summary>Called by ui.js when an item is clicked or tapped; <paramref name="option"/> is -1 for buttons.</summary>
    [JSExport]
    public static void OnUiActivate(string screenId, string itemId, int option)
    {
        Shell.ActivateItem(screenId, itemId, option);
        PushUi();
    }

    /// <summary>Called by ui.js when the mouse moves onto an item that does not have the focus.</summary>
    [JSExport]
    public static void OnUiHover(string screenId, string itemId)
    {
        Shell.FocusItem(screenId, itemId);
        PushUi();
    }

    /// <summary>Called by ui.js when the corner garage button is clicked or tapped.</summary>
    [JSExport]
    public static void OnGarageButton()
    {
        Shell.OpenGarage();
        PushUi();
    }

    /// <summary>Called by webgl.js after <c>webglcontextrestored</c>: recreates all GPU meshes.</summary>
    [JSExport]
    public static void OnContextRestored() => Graphics.RestoreResources();

    /// <summary>Called by audio.js when the audio state changes (first user gesture, hidden or visible tab, failure).</summary>
    [JSExport]
    public static void OnAudioStateChanged(string state) => _audio?.OnStateChanged(state);

    [JSExport]
    public static string GetStateJson() => EngineSnapshotJson.Serialize(Shell.Snapshot());

    // At most one interop call each, and only when the page texts, the top screen's model, the
    // frame-rate text, the HUD's texts, the HUD's values, the touch controls' layout or their state changed.
    private static void PushUi()
    {
        if (Shell.TryTakePageUpdate(out var page))
        {
            UiInterop.SetPage(page.Language, page.CanvasLabel, page.GarageButtonLabel, page.ShowGarageButton);
        }

        if (Shell.TryTakeUiUpdate(out var json))
        {
            UiInterop.Render(json);
        }

        if (Shell.TryTakeFrameRateUpdate(out var frameRate))
        {
            UiInterop.SetFrameRate(frameRate);
        }

        if (Shell.TryTakeHudTextsUpdate(out var hudTexts))
        {
            HudInterop.SetTexts(hudTexts);
        }

        if (Shell.TryTakeHudUpdate(out var hud))
        {
            HudInterop.Update(hud.Visible, hud.KeyHelpVisible, hud.Tool, hud.Fill, hud.Speed, hud.Camera);
        }

        if (Shell.TryTakeTouchLayoutUpdate(out var touchLayout))
        {
            TouchInterop.SetLayout(touchLayout);
        }

        if (Shell.TryTakeTouchUpdate(out var touch))
        {
            TouchInterop.Update(touch.Visible, touch.LeftX, touch.LeftY, touch.RightX, touch.RightY, touch.ActiveControls);
        }
    }
}
