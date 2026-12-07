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

    /// <param name="text">Status line text; empty hides it.</param>
    [JSImport("setStatus", "bagger/ui")]
    internal static partial void SetStatus(string text);

    /// <param name="language">Language code for the document's <c>lang</c> attribute.</param>
    /// <param name="canvasLabel">Accessible name of the game canvas.</param>
    /// <param name="garageLabel">Text of the corner garage button.</param>
    /// <param name="showGarageButton">Whether the garage button is shown.</param>
    [JSImport("setPage", "bagger/ui")]
    internal static partial void SetPage(string language, string canvasLabel, string garageLabel, bool showGarageButton);
}
