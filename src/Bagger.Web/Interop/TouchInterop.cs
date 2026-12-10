using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/touch.js (registered as module "bagger/touch" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class TouchInterop
{
    /// <param name="layoutJson">The controls' positions and labels as <c>Bagger.Core.Input.TouchJson</c>.</param>
    [JSImport("setLayout", "bagger/touch")]
    internal static partial void SetLayout(string layoutJson);

    /// <summary>Shows the controls' state; called only when it changed.</summary>
    /// <param name="visible">Whether the touch controls are shown.</param>
    /// <param name="leftX">The left knob's horizontal offset in joystick radii (right is +).</param>
    /// <param name="leftY">The left knob's vertical offset in joystick radii (down is +).</param>
    /// <param name="rightX">The right knob's horizontal offset.</param>
    /// <param name="rightY">The right knob's vertical offset.</param>
    /// <param name="activeControls">The controls a finger holds, one bit each.</param>
    [JSImport("update", "bagger/touch")]
    internal static partial void Update(bool visible, double leftX, double leftY, double rightX, double rightY, int activeControls);
}
