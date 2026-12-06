namespace Bagger.Core.Graphics;

/// <summary>What a frame cost the GPU: draw calls issued and triangles submitted.</summary>
/// <param name="DrawCalls">Number of draw calls.</param>
/// <param name="Triangles">Number of triangles drawn.</param>
public readonly record struct RenderStats(int DrawCalls, int Triangles)
{
    /// <summary>Sums two stats, e.g. of several batches in one frame.</summary>
    public static RenderStats operator +(RenderStats left, RenderStats right) =>
        new(left.DrawCalls + right.DrawCalls, left.Triangles + right.Triangles);

    /// <summary>Named alternative to <c>operator +</c>.</summary>
    public static RenderStats Add(RenderStats left, RenderStats right) => left + right;
}
