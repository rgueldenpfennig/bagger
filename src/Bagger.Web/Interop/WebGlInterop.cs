using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/webgl.js (registered as module "bagger/webgl" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class WebGlInterop
{
    private const string Module = "bagger/webgl";

    [JSImport("width", Module)]
    internal static partial int Width();

    [JSImport("height", Module)]
    internal static partial int Height();

    [JSImport("clear", Module)]
    internal static partial void Clear(double r, double g, double b, double a);
}
