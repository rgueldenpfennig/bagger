using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/hud.js (registered as module "bagger/hud" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class HudInterop
{
    /// <summary>Shows the HUD's values; called only when one of them changed.</summary>
    /// <param name="visible">Whether the HUD is shown.</param>
    /// <param name="keyHelpVisible">Whether the key help panel is shown.</param>
    /// <param name="tool">Current tool.</param>
    /// <param name="fill">Tool fill; empty hides it.</param>
    /// <param name="speed">Ground speed.</param>
    /// <param name="camera">Camera view.</param>
    [JSImport("update", "bagger/hud")]
    internal static partial void Update(bool visible, bool keyHelpVisible, string tool, string fill, string speed, string camera);

    /// <param name="textsJson">HUD labels and key help panel as <c>Bagger.Core.Hud.HudJson</c>.</param>
    [JSImport("setTexts", "bagger/hud")]
    internal static partial void SetTexts(string textsJson);
}
