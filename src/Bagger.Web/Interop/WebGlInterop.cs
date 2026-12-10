using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/webgl.js (registered as module "bagger/webgl" in main.js).</summary>
/// <remarks>
/// JS interop cannot marshal <c>Span&lt;float&gt;</c> (only byte, int and double spans), so float data
/// travels as the raw IEEE-754 bits in a <c>Span&lt;int&gt;</c>; webgl.js reads the same bytes through a
/// <c>Float32Array</c>. Spans are only valid during the call: JS copies them.
/// </remarks>
[SupportedOSPlatform("browser")]
internal static partial class WebGlInterop
{
    private const string Module = "bagger/webgl";

    [JSImport("width", Module)]
    internal static partial int Width();

    [JSImport("height", Module)]
    internal static partial int Height();

    /// <param name="ratio">Drawing-buffer pixels per CSS pixel; webgl.js resizes the buffer at once.</param>
    [JSImport("setPixelRatio", Module)]
    internal static partial void SetPixelRatio(double ratio);

    [JSImport("clear", Module)]
    internal static partial void Clear(double r, double g, double b, double a);

    /// <param name="handle">C#-assigned mesh handle.</param>
    /// <param name="vertexBits">Interleaved vertex floats as raw bits (see <c>Mesh.FloatsPerVertex</c>).</param>
    /// <param name="indices">Triangle indices.</param>
    [JSImport("createMesh", Module)]
    internal static partial void CreateMesh(
        int handle,
        [JSMarshalAs<JSType.MemoryView>] Span<int> vertexBits,
        [JSMarshalAs<JSType.MemoryView>] Span<int> indices);

    /// <param name="handle">Handle of an uploaded mesh whose index list stays the same.</param>
    /// <param name="vertexBits">The new interleaved vertex floats as raw bits.</param>
    [JSImport("updateMesh", Module)]
    internal static partial void UpdateMesh(int handle, [JSMarshalAs<JSType.MemoryView>] Span<int> vertexBits);

    [JSImport("deleteMesh", Module)]
    internal static partial void DeleteMesh(int handle);

    /// <param name="frameBits">View-projection matrix (16), light direction (3), light color (3), sky (3), ground (3) as raw float bits.</param>
    [JSImport("beginFrame", Module)]
    internal static partial void BeginFrame([JSMarshalAs<JSType.MemoryView>] Span<int> frameBits);

    /// <param name="shadowBits">Light view-projection (16), resolution, depth bias, normal offset as raw float bits.</param>
    /// <param name="meshHandles">Mesh handle per shadow caster.</param>
    /// <param name="matrixBits">Model matrix per shadow caster (16 floats) as raw float bits.</param>
    [JSImport("drawShadowCasters", Module)]
    internal static partial void DrawShadowCasters(
        [JSMarshalAs<JSType.MemoryView>] Span<int> shadowBits,
        [JSMarshalAs<JSType.MemoryView>] Span<int> meshHandles,
        [JSMarshalAs<JSType.MemoryView>] Span<int> matrixBits);

    /// <param name="meshHandles">Mesh handle per instance.</param>
    /// <param name="matrixBits">Model matrix per instance (16 floats) as raw float bits.</param>
    [JSImport("drawInstances", Module)]
    internal static partial void DrawInstances(
        [JSMarshalAs<JSType.MemoryView>] Span<int> meshHandles,
        [JSMarshalAs<JSType.MemoryView>] Span<int> matrixBits);
}
