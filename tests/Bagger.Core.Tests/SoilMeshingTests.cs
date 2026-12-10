using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SoilMeshingTests
{
    private const float Tolerance = 1e-5f;

    // 8 m × 8 m at 1 m spacing in 2 × 2 chunks of 4 cells (5 × 5 vertices each), floor at −4 m.
    private static readonly HeightfieldLayout Small = new(8, 1f, 4, -4f);

    private static void AssertClose(Vector3 expected, Vector3 actual, string what) =>
        Assert.IsLessThan(Tolerance, Vector3.Distance(expected, actual), $"{what}: expected {expected}, got {actual}.");

    [TestMethod]
    public void Build_AKnownPatch_HasOneVertexPerSampleAndTwoTrianglesPerCell()
    {
        var mesher = new HeightfieldMesher(new HeightfieldSoil(Small));

        var mesh = mesher.Build(new SoilChunkId(1, 0, 0));

        Assert.AreEqual(25, mesher.VerticesPerChunk);
        Assert.AreEqual(25, mesh.VertexCount);
        Assert.AreEqual(4 * 4 * 2, mesh.TriangleCount);
        Assert.AreEqual(new Vector3(0, 0, -4), mesh.GetPosition(0), "Chunk (1, 0) starts at sample (4, 0).");
        Assert.AreEqual(new Vector3(1, 0, -4), mesh.GetPosition(1), "Rows run along X.");
        Assert.AreEqual(new Vector3(0, 0, -3), mesh.GetPosition(5));
        Assert.AreEqual(new Vector3(4, 0, 0), mesh.GetPosition(24));
    }

    [TestMethod]
    public void Build_DefaultChunk_Has33By33Vertices()
    {
        var mesh = new HeightfieldMesher(new HeightfieldSoil()).Build(new SoilChunkId(7, 0, 7));

        Assert.AreEqual(33 * 33, mesh.VertexCount);
        Assert.AreEqual(32 * 32 * 2, mesh.TriangleCount);
        Assert.AreEqual(new Vector3(32, 0, 32), mesh.GetPosition((33 * 33) - 1));
    }

    [TestMethod]
    public void Build_PositionsFollowTheHeightsAndTrianglesFaceUp()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => MathF.Sin(x) + (0.3f * z));
        var mesh = new HeightfieldMesher(soil).Build(new SoilChunkId(0, 0, 1));

        Assert.AreEqual((float)soil.GetHeight(0, 4), mesh.GetPosition(0).Y);
        Assert.AreEqual((float)soil.GetHeight(3, 6), mesh.GetPosition((2 * 5) + 3).Y);
        var indices = mesh.Indices;
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            var a = mesh.GetPosition(indices[3 * t]);
            var normal = Vector3.Cross(mesh.GetPosition(indices[(3 * t) + 1]) - a, mesh.GetPosition(indices[(3 * t) + 2]) - a);
            Assert.IsGreaterThan(0f, normal.Y, $"Triangle {t} winds counter-clockwise seen from above.");
        }
    }

    [TestMethod]
    public void Build_TrianglesSplitCellsLikeTheSoilInterpolates()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => x == 1 && z == 0 ? 1f : 0f);
        var mesh = new HeightfieldMesher(soil).Build(new SoilChunkId(1, 0, 1));

        // Cell (0, 0) of chunk (1, 1) has its (+X, −Z) corner raised; the triangle with it is (0,0)–(1,1)–(1,0).
        CollectionAssert.AreEqual(new[] { 0, 5, 6, 0, 6, 1 }, mesh.Indices[..6].ToArray());
        Assert.AreEqual(1f, mesh.GetPosition(1).Y);
    }

    [TestMethod]
    public void Build_NormalsAreSmoothAndPointUpOnFlatSoil()
    {
        var mesh = new HeightfieldMesher(new HeightfieldSoil(Small)).Build(new SoilChunkId(0, 0, 0));

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            Assert.AreEqual(Vector3.UnitY, mesh.GetNormal(i));
        }
    }

    [TestMethod]
    public void Build_NormalsFollowTheSlopeAlsoOnTheEdgeOfTheGrid()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => (0.5f * x) - (0.25f * z));
        var mesh = new HeightfieldMesher(soil).Build(new SoilChunkId(0, 0, 0));
        var expected = Vector3.Normalize(new Vector3(-0.5f, 1, 0.25f));

        AssertClose(expected, mesh.GetNormal(0), "Corner of the grid (one-sided differences)");
        AssertClose(expected, mesh.GetNormal(12), "Inside (central differences)");
        AssertClose(expected, mesh.GetNormal(24), "Chunk corner inside the grid");
        MeshAssert.HasUnitNormals(mesh);
    }

    [TestMethod]
    public void Build_NeighborChunksShareTheirBorderVertices()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => MathF.Sin(x * 1.7f) * MathF.Cos(z));
        var mesher = new HeightfieldMesher(soil);
        var left = mesher.Build(new SoilChunkId(0, 0, 0));
        var right = mesher.Build(new SoilChunkId(1, 0, 0));

        for (var row = 0; row <= 4; row++)
        {
            var a = (row * 5) + 4;
            var b = row * 5;
            Assert.AreEqual(left.GetPosition(a), right.GetPosition(b), $"Row {row}: position");
            Assert.AreEqual(left.GetNormal(a), right.GetNormal(b), $"Row {row}: no seam in the shading");
            Assert.AreEqual(left.GetColor(a), right.GetColor(b), $"Row {row}: color");
        }
    }

    [TestMethod]
    public void Build_ColorsShowTheDepthBelowTheOriginalSurface()
    {
        var soil = new HeightfieldSoil(Small);
        soil.Remove(OrientedBox.AxisAligned(new Vector3(-4.5f, -1, -4.5f), new Vector3(-3.5f, 1, -3.5f)), 100); // sample (0, 0)
        soil.Remove(OrientedBox.AxisAligned(new Vector3(-3.5f, -9, -4.5f), new Vector3(-2.5f, 1, -3.5f)), 100); // sample (1, 0)
        soil.Deposit(new Vector3(-2, 0, -2), 2); // a pile around sample (2, 2), 0.48 m high
        var mesh = new HeightfieldMesher(soil).Build(new SoilChunkId(0, 0, 0));

        AssertClose(SoilColors.Soil.Linear, mesh.GetColor(0), "1 m below the surface");
        AssertClose(SoilColors.Deep.Linear, mesh.GetColor(1), "Dug down to the floor");
        AssertClose(SoilColors.Grass.Linear, mesh.GetColor(4), "Untouched");
        AssertClose(SoilColors.Soil.Linear, mesh.GetColor((2 * 5) + 2), "The top of the pile is loose soil");
    }

    [TestMethod]
    public void Build_SharesOneIndexListAcrossChunksAndRebuilds()
    {
        var soil = new HeightfieldSoil(Small);
        var mesher = new HeightfieldMesher(soil);
        var first = mesher.Build(new SoilChunkId(0, 0, 0));
        soil.Deposit(new Vector3(-2, 0, -2), 1);

        var second = mesher.Build(new SoilChunkId(0, 0, 0));
        var other = mesher.Build(new SoilChunkId(1, 0, 1));

        Assert.IsTrue(first.Indices == second.Indices, "Same array.");
        Assert.IsTrue(first.Indices == other.Indices, "Same array.");
        Assert.AreNotEqual(first.GetPosition(12), second.GetPosition(12));
    }

    [TestMethod]
    public void Build_RejectsChunksOfOtherSoil()
    {
        var mesher = new HeightfieldMesher(new HeightfieldSoil(Small));

        foreach (var chunk in new[] { new SoilChunkId(-1, 0, 0), new SoilChunkId(2, 0, 0), new SoilChunkId(0, 0, -1), new SoilChunkId(0, 0, 2), new SoilChunkId(0, 1, 0) })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => mesher.Build(chunk), chunk.ToString());
        }

        Assert.ThrowsExactly<ArgumentNullException>(() => new HeightfieldMesher(null!));
    }

    [TestMethod]
    public void Colors_BlendFromGrassToSoilWithDepthAndDarkenNearTheFloor()
    {
        AssertClose(SoilColors.Grass.Linear, SoilColors.At(0, 4), "Surface");
        AssertClose(SoilColors.Grass.Linear, SoilColors.At(SoilColors.TopsoilDepth, 4), "Bottom of the topsoil");
        AssertClose(SoilColors.Soil.Linear, SoilColors.At(SoilColors.SoilDepth, 4), "Soil");
        AssertClose(SoilColors.Soil.Linear, SoilColors.At(2, 2), "Deeper soil");
        AssertClose(SoilColors.Soil.Linear, SoilColors.At(-1, 5), "Piled-up soil");
        AssertClose(Vector3.Lerp(SoilColors.Grass.Linear, SoilColors.Soil.Linear, 0.5f), SoilColors.At(0.175f, 4), "Halfway through the topsoil");
        AssertClose(Vector3.Lerp(SoilColors.Soil.Linear, SoilColors.Deep.Linear, 0.5f), SoilColors.At(3.5f, 0.5f), "Half a meter above the floor");
        AssertClose(SoilColors.Deep.Linear, SoilColors.At(4, 0), "On the floor");
    }

    [TestMethod]
    public void Colors_AreSpecifiedInSrgbAndMeshedLinear()
    {
        AssertClose(ColorSpace.SrgbToLinear(new Vector3(0.40f, 0.55f, 0.24f)), SoilColors.At(0, 4), "Grass");
        Assert.AreEqual(new Vector3(0.55f, 0.41f, 0.26f), SoilColors.Soil.Srgb);
        Assert.IsLessThan(SoilColors.Soil.Srgb.X, SoilColors.Soil.Linear.X, "Linear values of mid tones are darker.");
    }
}
