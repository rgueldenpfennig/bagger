using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Bagger.Core;
using Bagger.Core.Diagnostics;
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

    private static GameShell Shell =>
        _shell ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    private static WebGlGraphicsDevice Graphics =>
        _graphics ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    [JSExport]
    public static void Start()
    {
        _graphics = new WebGlGraphicsDevice();
        _shell = new GameShell(new ReferenceScene(), _graphics);
        Shell.Start();
        PushUi();
    }

    [JSExport]
    public static void OnFrame(double timestampMs)
    {
        Shell.OnFrame(timestampMs);
        PushUi();
    }

    [JSExport]
    public static void OnKey(string code, bool isDown)
    {
        Shell.OnKey(code, isDown);
        PushUi();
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

    /// <summary>Called by webgl.js after <c>webglcontextrestored</c>: recreates all GPU meshes.</summary>
    [JSExport]
    public static void OnContextRestored() => Graphics.RestoreResources();

    [JSExport]
    public static string GetStateJson() => EngineSnapshotJson.Serialize(Shell.Snapshot());

    // One interop call, and only when the top screen's model changed.
    private static void PushUi()
    {
        if (Shell.TryTakeUiUpdate(out var json))
        {
            UiInterop.Render(json);
        }
    }
}
