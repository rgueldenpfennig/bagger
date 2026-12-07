using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/ui.js (registered as module "bagger/ui" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class UiInterop
{
    /// <param name="screenJson">The top screen as <c>Bagger.Core.Ui.ScreenJson</c>, or <c>null</c> to close the overlay.</param>
    [JSImport("render", "bagger/ui")]
    internal static partial void Render(string screenJson);

    /// <param name="text">Frame-rate readout, e.g. "60 FPS"; empty hides it.</param>
    [JSImport("setFrameRate", "bagger/ui")]
    internal static partial void SetFrameRate(string text);
}
