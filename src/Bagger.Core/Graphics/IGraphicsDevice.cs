using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// The 3D rendering backend as seen by game code. Implemented with WebGL2 in Bagger.Web and with
/// fakes in unit tests. Extend this interface as the game needs it.
/// </summary>
/// <remarks>
/// A frame is drawn as <see cref="Clear"/>, <see cref="BeginFrame"/>, optionally <see cref="DrawShadowCasters"/>,
/// then one or more <see cref="DrawInstances"/> calls. Mesh handles stay valid until <see cref="DeleteMesh"/>, also
/// across a graphics context loss (the backend recreates the GPU resources itself).
/// </remarks>
public interface IGraphicsDevice
{
    /// <summary>Current drawing-buffer width in device pixels.</summary>
    int Width { get; }

    /// <summary>Current drawing-buffer height in device pixels.</summary>
    int Height { get; }

    /// <summary>
    /// Drawing-buffer pixels per CSS pixel: the backend sizes the drawing buffer to the displayed size times this ratio
    /// (see <see cref="Graphics.PixelRatio.Effective"/>). Starts at 1.
    /// </summary>
    double PixelRatio { get; set; }

    /// <summary>Draw calls and triangles of the most recent frame (reset by <see cref="BeginFrame"/>).</summary>
    RenderStats LastFrameStats { get; }

    /// <summary>Clears color and depth buffers. <paramref name="color"/> components are RGBA in 0..1.</summary>
    void Clear(Vector4 color);

    /// <summary>Uploads <paramref name="mesh"/> to the GPU and returns a handle for drawing it.</summary>
    int CreateMesh(Mesh mesh);

    /// <summary>
    /// Replaces the data of the existing mesh <paramref name="handle"/> with <paramref name="mesh"/>, e.g. after the
    /// soil under it changed. The handle stays the same. Cheapest when the index list stays the same: then only the
    /// vertex data is uploaded again.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="handle"/> is not a live mesh.</exception>
    void UpdateMesh(int handle, Mesh mesh);

    /// <summary>Releases the GPU resources of a mesh. Unknown handles are ignored.</summary>
    void DeleteMesh(int handle);

    /// <summary>Starts a frame: sets the camera matrices and lighting used by subsequent draws.</summary>
    void BeginFrame(in Matrix4x4 view, in Matrix4x4 projection, in SceneLighting lighting);

    /// <summary>
    /// Renders the depth of every instance of <paramref name="casters"/> into the shadow map, seen from the light as
    /// <paramref name="pass"/> describes (sent to the backend in one call). The frame's following
    /// <see cref="DrawInstances"/> calls are then shadowed by them; a frame without this call is drawn unshadowed.
    /// Its draw calls count toward <see cref="LastFrameStats"/>.
    /// </summary>
    void DrawShadowCasters(in ShadowPass pass, InstanceBatch casters);

    /// <summary>Draws every instance of <paramref name="batch"/> (sent to the backend in one call).</summary>
    void DrawInstances(InstanceBatch batch);
}
