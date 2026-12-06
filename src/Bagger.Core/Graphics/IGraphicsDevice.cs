using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// The 3D rendering backend as seen by game code. Implemented with WebGL2 in Bagger.Web and with
/// fakes in unit tests. Extend this interface (meshes, shaders, cameras, ...) as the game needs it.
/// </summary>
public interface IGraphicsDevice
{
    /// <summary>Current drawing-buffer width in device pixels.</summary>
    int Width { get; }

    /// <summary>Current drawing-buffer height in device pixels.</summary>
    int Height { get; }

    /// <summary>Clears color and depth buffers. <paramref name="color"/> components are RGBA in 0..1.</summary>
    void Clear(Vector4 color);
}
