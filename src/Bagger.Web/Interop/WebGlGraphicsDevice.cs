using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Bagger.Core.Graphics;

namespace Bagger.Web.Interop;

/// <summary><see cref="IGraphicsDevice"/> backed by a WebGL2 context via JS interop.</summary>
[SupportedOSPlatform("browser")]
internal sealed class WebGlGraphicsDevice : IGraphicsDevice
{
    // View-projection (16) + light direction (3) + light color (3) + sky (3) + ground (3).
    private const int FrameFloats = 28;

    // Light view-projection (16) + resolution + depth bias + normal offset.
    private const int ShadowFloats = 19;

    private readonly MeshRegistry _meshes = new();
    private readonly float[] _frame = new float[FrameFloats];
    private double _pixelRatio = 1;
    private readonly float[] _shadow = new float[ShadowFloats];

    public int Width => WebGlInterop.Width();

    public int Height => WebGlInterop.Height();

    public double PixelRatio
    {
        get => _pixelRatio;
        set
        {
            if (value != _pixelRatio)
            {
                _pixelRatio = value;
                WebGlInterop.SetPixelRatio(value);
            }
        }
    }

    public RenderStats LastFrameStats { get; private set; }

    public void Clear(Vector4 color) => WebGlInterop.Clear(color.X, color.Y, color.Z, color.W);

    public int CreateMesh(Mesh mesh)
    {
        var handle = _meshes.Add(mesh);
        Upload(handle, mesh);
        return handle;
    }

    public void UpdateMesh(int handle, Mesh mesh)
    {
        var old = _meshes.Replace(handle, mesh);
        if (old.Indices.SequenceEqual(mesh.Indices))
        {
            WebGlInterop.UpdateMesh(handle, AsWritable(MemoryMarshal.Cast<float, int>(mesh.Vertices)));
        }
        else
        {
            Upload(handle, mesh);
        }
    }

    public void DeleteMesh(int handle)
    {
        if (_meshes.Remove(handle))
        {
            WebGlInterop.DeleteMesh(handle);
        }
    }

    public void BeginFrame(in Matrix4x4 view, in Matrix4x4 projection, in SceneLighting lighting)
    {
        LastFrameStats = default;
        var frame = _frame.AsSpan();
        MemoryMarshal.Write(MemoryMarshal.AsBytes(frame), view * projection);
        lighting.LightDirection.CopyTo(frame[16..]);
        lighting.LightColor.CopyTo(frame[19..]);
        lighting.SkyColor.CopyTo(frame[22..]);
        lighting.GroundColor.CopyTo(frame[25..]);
        WebGlInterop.BeginFrame(MemoryMarshal.Cast<float, int>(frame));
    }

    public void DrawShadowCasters(in ShadowPass pass, InstanceBatch casters)
    {
        // Validates every handle before anything reaches JS.
        LastFrameStats += _meshes.Measure(casters);
        var shadow = _shadow.AsSpan();
        MemoryMarshal.Write(MemoryMarshal.AsBytes(shadow), pass.ViewProjection);
        shadow[16] = pass.Resolution;
        shadow[17] = pass.DepthBias;
        shadow[18] = pass.NormalOffset;
        WebGlInterop.DrawShadowCasters(
            MemoryMarshal.Cast<float, int>(shadow),
            AsWritable(casters.MeshHandles),
            AsWritable(MemoryMarshal.Cast<float, int>(casters.ModelMatrices)));
    }

    public void DrawInstances(InstanceBatch batch)
    {
        // Validates every handle before anything reaches JS.
        LastFrameStats += _meshes.Measure(batch);
        WebGlInterop.DrawInstances(AsWritable(batch.MeshHandles), AsWritable(MemoryMarshal.Cast<float, int>(batch.ModelMatrices)));
    }

    /// <summary>Re-uploads every live mesh after the WebGL context was restored (handles stay the same).</summary>
    public void RestoreResources()
    {
        foreach (var (handle, mesh) in _meshes.Entries)
        {
            Upload(handle, mesh);
        }
    }

    private static void Upload(int handle, Mesh mesh) =>
        WebGlInterop.CreateMesh(handle, AsWritable(MemoryMarshal.Cast<float, int>(mesh.Vertices)), AsWritable(mesh.Indices));

    // JS interop only marshals Span<T>, not ReadOnlySpan<T>. webgl.js only reads (copies) the data.
    private static Span<int> AsWritable(ReadOnlySpan<int> span) =>
        MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(span), span.Length);
}
