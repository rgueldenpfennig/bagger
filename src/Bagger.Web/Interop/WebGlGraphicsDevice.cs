using System.Numerics;
using System.Runtime.Versioning;
using Bagger.Core.Graphics;

namespace Bagger.Web.Interop;

/// <summary><see cref="IGraphicsDevice"/> backed by a WebGL2 context via JS interop.</summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGlGraphicsDevice : IGraphicsDevice
{
    public int Width => WebGlInterop.Width();

    public int Height => WebGlInterop.Height();

    public void Clear(Vector4 color) => WebGlInterop.Clear(color.X, color.Y, color.Z, color.W);
}
