using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// Immutable triangle mesh in the GPU vertex layout: interleaved position, normal and color
/// (<see cref="FloatsPerVertex"/> floats per vertex) plus 32-bit triangle indices. Front faces wind
/// counter-clockwise. Build meshes with <see cref="MeshBuilder"/>.
/// </summary>
public sealed class Mesh
{
    /// <summary>Floats per vertex: position (3), normal (3), color (3).</summary>
    public const int FloatsPerVertex = 9;

    /// <summary>Offset of the position (x, y, z) within a vertex, in floats.</summary>
    public const int PositionOffset = 0;

    /// <summary>Offset of the unit normal (x, y, z) within a vertex, in floats.</summary>
    public const int NormalOffset = 3;

    /// <summary>Offset of the linear RGB color (0..1) within a vertex, in floats.</summary>
    public const int ColorOffset = 6;

    private readonly float[] _vertices;
    private readonly int[] _indices;

    internal Mesh(float[] vertices, int[] indices)
    {
        _vertices = vertices;
        _indices = indices;
    }

    /// <summary>Interleaved vertex data, <see cref="FloatsPerVertex"/> floats per vertex.</summary>
    public ReadOnlySpan<float> Vertices => _vertices;

    /// <summary>Triangle list indices (three per triangle, counter-clockwise front faces).</summary>
    public ReadOnlySpan<int> Indices => _indices;

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _vertices.Length / FloatsPerVertex;

    /// <summary>Number of triangles.</summary>
    public int TriangleCount => _indices.Length / 3;

    /// <summary>Position of vertex <paramref name="index"/>.</summary>
    public Vector3 GetPosition(int index) => Read(index, PositionOffset);

    /// <summary>Normal of vertex <paramref name="index"/>.</summary>
    public Vector3 GetNormal(int index) => Read(index, NormalOffset);

    /// <summary>Color of vertex <paramref name="index"/>.</summary>
    public Vector3 GetColor(int index) => Read(index, ColorOffset);

    private Vector3 Read(int index, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, VertexCount);
        return new Vector3(_vertices.AsSpan((index * FloatsPerVertex) + offset, 3));
    }
}
