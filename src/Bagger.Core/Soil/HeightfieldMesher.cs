using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Soil;

/// <summary>Builds the render mesh of one soil chunk. Separate from the soil's storage, so each can change on its own.</summary>
public interface ISoilMesher
{
    /// <summary>Builds the mesh of <paramref name="chunk"/> in world coordinates (drawn with the identity model matrix).</summary>
    Mesh Build(SoilChunkId chunk);
}

/// <summary>
/// The colors of soil by how deep it lies below the untouched surface, so dug areas read clearly: grass and topsoil
/// on the surface, brown soil below it (and on piles of loose soil), darker soil close to the floor. The colors are
/// specified in sRGB; the mesh carries linear colors, blended in linear RGB.
/// </summary>
public static class SoilColors
{
    /// <summary>The untouched surface.</summary>
    public static readonly SrgbColor Grass = new(0.40f, 0.55f, 0.24f);

    /// <summary>Soil below the topsoil, and soil piled up above the surface.</summary>
    public static readonly SrgbColor Soil = new(0.55f, 0.41f, 0.26f);

    /// <summary>Soil right above the floor.</summary>
    public static readonly SrgbColor Deep = new(0.30f, 0.22f, 0.15f);

    /// <summary>Up to this depth (or height of a pile) in meters the surface stays <see cref="Grass"/>.</summary>
    public const float TopsoilDepth = 0.05f;

    /// <summary>From this depth (or height of a pile) in meters on it is fully <see cref="Soil"/>.</summary>
    public const float SoilDepth = 0.3f;

    /// <summary>Within this height above the floor in meters it darkens toward <see cref="Deep"/>.</summary>
    public const float DeepBand = 1f;

    /// <summary>
    /// The color of a surface point <paramref name="depth"/> meters below the untouched surface (negative: above it)
    /// and <paramref name="aboveFloor"/> meters above the floor, in linear RGB (the vertex color).
    /// </summary>
    public static Vector3 At(float depth, float aboveFloor)
    {
        var soil = Math.Clamp((MathF.Abs(depth) - TopsoilDepth) / (SoilDepth - TopsoilDepth), 0f, 1f);
        var deep = 1 - Math.Clamp(aboveFloor / DeepBand, 0f, 1f);
        return Vector3.Lerp(Vector3.Lerp(Grass.Linear, Soil.Linear, soil), Deep.Linear, deep);
    }
}

/// <summary>
/// Meshes a <see cref="HeightfieldSoil"/> chunk as a grid with one vertex per sample (shared by its triangles, for
/// smooth shading) and two triangles per cell, split like <see cref="HeightfieldSoil"/> interpolates. Normals come
/// from the neighboring samples, also across chunk borders, so no seams show; colors from <see cref="SoilColors"/>.
/// </summary>
public sealed class HeightfieldMesher : ISoilMesher
{
    private readonly HeightfieldSoil _soil;
    private readonly int[] _indices;

    /// <summary>Creates a mesher for <paramref name="soil"/>.</summary>
    public HeightfieldMesher(HeightfieldSoil soil)
    {
        ArgumentNullException.ThrowIfNull(soil);
        _soil = soil;
        _indices = BuildIndices(soil.Layout.ChunkCells);
    }

    /// <summary>Vertices per chunk mesh: (cells per chunk side + 1)².</summary>
    public int VerticesPerChunk => (_soil.Layout.ChunkCells + 1) * (_soil.Layout.ChunkCells + 1);

    /// <inheritdoc />
    /// <remarks>Every chunk mesh shares one index array: only the vertex data differs between chunks and edits.</remarks>
    public Mesh Build(SoilChunkId chunk)
    {
        var layout = _soil.Layout;
        var chunks = layout.ChunksPerSide;
        if (chunk.X < 0 || chunk.X >= chunks || chunk.Z < 0 || chunk.Z >= chunks || chunk.Y != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunk), chunk, "Not a chunk of this soil.");
        }

        var size = layout.ChunkCells;
        var vertices = new float[VerticesPerChunk * Mesh.FloatsPerVertex];
        var offset = 0;
        for (var row = 0; row <= size; row++)
        {
            var j = (chunk.Z * size) + row;
            for (var column = 0; column <= size; column++)
            {
                var i = (chunk.X * size) + column;
                var height = (float)_soil.GetHeight(i, j);
                var position = new Vector3(layout.Coordinate(i), height, layout.Coordinate(j));
                var color = SoilColors.At(_soil.GetOriginalHeight(i, j) - height, height - layout.Floor);
                position.CopyTo(vertices, offset);
                Normal(i, j).CopyTo(vertices, offset + Mesh.NormalOffset);
                color.CopyTo(vertices, offset + Mesh.ColorOffset);
                offset += Mesh.FloatsPerVertex;
            }
        }

        return new Mesh(vertices, _indices);
    }

    // Central differences inside the grid, one-sided on its edges.
    private Vector3 Normal(int i, int j)
    {
        var layout = _soil.Layout;
        var last = layout.Cells;
        int left = Math.Max(i - 1, 0), right = Math.Min(i + 1, last);
        int back = Math.Max(j - 1, 0), front = Math.Min(j + 1, last);
        var slopeX = (_soil.GetHeight(right, j) - _soil.GetHeight(left, j)) / ((right - left) * layout.Spacing);
        var slopeZ = (_soil.GetHeight(i, front) - _soil.GetHeight(i, back)) / ((front - back) * layout.Spacing);
        return Vector3.Normalize(new Vector3((float)-slopeX, 1, (float)-slopeZ));
    }

    // Two counter-clockwise (seen from above) triangles per cell, split along the (−X, −Z)–(+X, +Z) diagonal.
    private static int[] BuildIndices(int size)
    {
        var indices = new int[size * size * 6];
        var stride = size + 1;
        var next = 0;
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                var v00 = (row * stride) + column;
                var v10 = v00 + 1;
                var v01 = v00 + stride;
                var v11 = v01 + 1;
                indices[next++] = v00;
                indices[next++] = v01;
                indices[next++] = v11;
                indices[next++] = v00;
                indices[next++] = v11;
                indices[next++] = v10;
            }
        }

        return indices;
    }
}
