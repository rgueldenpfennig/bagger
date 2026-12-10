using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Bagger.Core.Graphics;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/display.js (registered as module "bagger/display" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class DisplayInterop
{
    [JSImport("requestFullscreen", "bagger/display")]
    internal static partial void RequestFullscreen();

    [JSImport("exitFullscreen", "bagger/display")]
    internal static partial void ExitFullscreen();
}

/// <summary>
/// <see cref="IDisplay"/> backed by the browser's Fullscreen API. <see cref="GameHost.OnUiActivate"/> and
/// <see cref="GameHost.OnKey"/> run inside the click, tap or key press, so the browser still counts the request as a
/// user gesture.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class BrowserDisplay : IDisplay
{
    public void RequestFullscreen() => DisplayInterop.RequestFullscreen();

    public void ExitFullscreen() => DisplayInterop.ExitFullscreen();
}
