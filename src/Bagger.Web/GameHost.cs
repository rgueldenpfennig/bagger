using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Bagger.Core;
using Bagger.Core.Diagnostics;
using Bagger.Web.Interop;

namespace Bagger.Web;

/// <summary>
/// [JSExport] entry points called by wwwroot/main.js. Deliberately thin: it forwards browser events
/// to <see cref="GameLoop"/>, which holds all unit-testable logic.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class GameHost
{
    private static GameLoop? _loop;
    private static WebGlGraphicsDevice? _graphics;

    private static GameLoop Loop =>
        _loop ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    private static WebGlGraphicsDevice Graphics =>
        _graphics ?? throw new InvalidOperationException("GameHost.Start has not been called.");

    [JSExport]
    public static void Start()
    {
        _graphics = new WebGlGraphicsDevice();
        _loop = new GameLoop(new ReferenceScene(), _graphics);
    }

    [JSExport]
    public static void OnFrame(double timestampMs) => Loop.OnFrame(timestampMs);

    [JSExport]
    public static void OnKey(string code, bool isDown) => Loop.OnKey(code, isDown);

    [JSExport]
    public static void OnBlur() => Loop.OnBlur();

    /// <summary>Called by webgl.js after <c>webglcontextrestored</c>: recreates all GPU meshes.</summary>
    [JSExport]
    public static void OnContextRestored() => Graphics.RestoreResources();

    [JSExport]
    public static string GetStateJson() => EngineSnapshotJson.Serialize(Loop.Snapshot());
}
