using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class MeshBuilderTests
{
    private static readonly Vector3 Red = new(1, 0, 0);

    [TestMethod]
    public void AddBox_Has24VerticesAnd12Triangles()
    {
        var mesh = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, Red).Build();

        Assert.AreEqual(24, mesh.VertexCount);
        Assert.AreEqual(12, mesh.TriangleCount);
        Assert.HasCount(36, mesh.Indices.ToArray());
    }

    [TestMethod]
    public void AddBox_IsClosedOutwardAndFlatShaded()
    {
        var center = new Vector3(1, 2, 3);

        var mesh = new MeshBuilder().AddBox(center, new Vector3(2, 1, 4), Red).Build();

        MeshAssert.All(mesh, center);
    }

    [TestMethod]
    public void AddBox_SpansCenterPlusMinusHalfSize()
    {
        var mesh = new MeshBuilder().AddBox(new Vector3(1, 2, 3), new Vector3(2, 4, 6), Red).Build();

        var (min, max) = Bounds(mesh);
        Assert.AreEqual(new Vector3(0, 0, 0), min);
        Assert.AreEqual(new Vector3(2, 4, 6), max);
    }

    [TestMethod]
    public void AddBox_HasSixAxisAlignedFaceNormals()
    {
        var mesh = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, Red).Build();

        var normals = Enumerable.Range(0, mesh.VertexCount).Select(mesh.GetNormal).Distinct().ToArray();

        Assert.HasCount(6, normals);
        foreach (var axis in (Vector3[])[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ])
        {
            Assert.IsTrue(normals.Any(n => Vector3.Distance(n, axis) < 1e-6f), $"Missing +{axis}");
            Assert.IsTrue(normals.Any(n => Vector3.Distance(n, -axis) < 1e-6f), $"Missing -{axis}");
        }
    }

    [TestMethod]
    public void Vertices_CarryTheColor()
    {
        var color = new Vector3(0.1f, 0.2f, 0.3f);

        var mesh = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, color).Build();

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            Assert.AreEqual(color, mesh.GetColor(i));
        }
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(8)]
    [DataRow(24)]
    [DataRow(100)]
    public void AddCylinder_CountsScaleWithSegments(int segments)
    {
        var mesh = new MeshBuilder().AddCylinder(Vector3.Zero, 0.5f, 2f, segments, Red).Build();

        Assert.AreEqual(6 * segments, mesh.VertexCount);
        Assert.AreEqual((4 * segments) - 4, mesh.TriangleCount);
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(12)]
    [DataRow(100)]
    public void AddCylinder_IsClosedOutwardAndFlatShaded(int segments)
    {
        var center = new Vector3(-1, 0.5f, 2);

        var mesh = new MeshBuilder().AddCylinder(center, 0.5f, 2f, segments, Red).Build();

        MeshAssert.All(mesh, center);
    }

    [TestMethod]
    public void AddCylinder_AxisIsVertical()
    {
        var mesh = new MeshBuilder().AddCylinder(new Vector3(0, 1, 0), 0.5f, 2f, 16, Red).Build();

        var (min, max) = Bounds(mesh);
        Assert.AreEqual(0f, min.Y, 1e-6f);
        Assert.AreEqual(2f, max.Y, 1e-6f);
        Assert.AreEqual(0.5f, max.X, 1e-6f);
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            var p = mesh.GetPosition(i);
            Assert.AreEqual(0.5f, new Vector2(p.X, p.Z).Length(), 1e-5f);
        }
    }

    [TestMethod]
    public void AddWedge_Has18VerticesAnd8Triangles()
    {
        var mesh = new MeshBuilder().AddWedge(Vector3.Zero, Vector3.One, Red).Build();

        Assert.AreEqual(18, mesh.VertexCount);
        Assert.AreEqual(8, mesh.TriangleCount);
    }

    [TestMethod]
    public void AddWedge_IsClosedOutwardAndFlatShaded()
    {
        var center = new Vector3(0, 1, 0);
        var size = new Vector3(2, 1, 1);

        var mesh = new MeshBuilder().AddWedge(center, size, Red).Build();

        // The box center lies on the sloped face; the triangle centroid is strictly inside.
        MeshAssert.All(mesh, center + new Vector3(-size.X / 6, -size.Y / 6, 0));
    }

    [TestMethod]
    public void AddWedge_SlopesDownTowardPositiveX()
    {
        var mesh = new MeshBuilder().AddWedge(Vector3.Zero, new Vector3(2, 1, 1), Red).Build();

        var topCorners = Enumerable.Range(0, mesh.VertexCount).Select(mesh.GetPosition).Where(p => p.Y > 0.49f).Distinct().ToArray();

        Assert.IsTrue(topCorners.All(p => p.X < -0.99f), "Only the −X edge reaches full height.");
        Assert.AreEqual(new Vector3(-1, -0.5f, -0.5f), Bounds(mesh).Min);
        Assert.AreEqual(new Vector3(1, 0.5f, 0.5f), Bounds(mesh).Max);
    }

    [TestMethod]
    public void AddPrism_HexagonProfileIsClosedAndOutward()
    {
        Vector2[] hexagon = [.. Enumerable.Range(0, 6).Select(i => new Vector2(MathF.Cos(i * MathF.PI / 3), MathF.Sin(i * MathF.PI / 3)))];
        var center = new Vector3(3, 0, 0);

        var mesh = new MeshBuilder().AddPrism(hexagon, 2f, center, Red).Build();

        Assert.AreEqual(36, mesh.VertexCount);
        Assert.AreEqual(20, mesh.TriangleCount);
        MeshAssert.All(mesh, center);
    }

    [TestMethod]
    public void AddPrism_RejectsClockwiseProfile()
    {
        Vector2[] clockwise = [new(0, 0), new(0, 1), new(1, 0)];

        Assert.ThrowsExactly<ArgumentException>(() => new MeshBuilder().AddPrism(clockwise, 1, Vector3.Zero, Red));
    }

    [TestMethod]
    public void AddPrism_RejectsConcaveProfile()
    {
        Vector2[] arrow = [new(0, 0), new(2, 1), new(0, 2), new(1, 1)];

        Assert.ThrowsExactly<ArgumentException>(() => new MeshBuilder().AddPrism(arrow, 1, Vector3.Zero, Red));
    }

    [TestMethod]
    public void AddPrism_RejectsTooFewPoints()
    {
        Vector2[] line = [new(0, 0), new(1, 0)];

        Assert.ThrowsExactly<ArgumentException>(() => new MeshBuilder().AddPrism(line, 1, Vector3.Zero, Red));
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void Primitives_RejectInvalidDimensions(float bad)
    {
        var builder = new MeshBuilder();
        Vector2[] triangle = [new(0, 0), new(1, 0), new(0, 1)];

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddBox(Vector3.Zero, new Vector3(1, bad, 1), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddBox(Vector3.Zero, new Vector3(bad, 1, 1), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddBox(Vector3.Zero, new Vector3(1, 1, bad), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddWedge(Vector3.Zero, new Vector3(bad, 1, 1), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddWedge(Vector3.Zero, new Vector3(1, bad, 1), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddWedge(Vector3.Zero, new Vector3(1, 1, bad), Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddCylinder(Vector3.Zero, bad, 1, 8, Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddCylinder(Vector3.Zero, 1, bad, 8, Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddPrism(triangle, bad, Vector3.Zero, Red));
        Assert.AreEqual(0, builder.VertexCount);
    }

    [TestMethod]
    public void AddCylinder_RejectsFewerThanThreeSegments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new MeshBuilder().AddCylinder(Vector3.Zero, 1, 1, 2, Red));
    }

    [TestMethod]
    public void AddQuad_UsesCounterClockwiseFrontFace()
    {
        var mesh = new MeshBuilder()
            .AddQuad(new(0, 0, 0), new(0, 0, 1), new(1, 0, 1), new(1, 0, 0), Red)
            .Build();

        Assert.AreEqual(4, mesh.VertexCount);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3 }, mesh.Indices.ToArray());
        Assert.AreEqual(Vector3.UnitY, mesh.GetNormal(0));
    }

    [TestMethod]
    public void AddTriangle_ComputesFaceNormal()
    {
        var mesh = new MeshBuilder().AddTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Red).Build();

        Assert.AreEqual(Vector3.UnitZ, mesh.GetNormal(2));
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, mesh.Indices.ToArray());
    }

    [TestMethod]
    public void AddPolygon_RejectsDegenerateInput()
    {
        var builder = new MeshBuilder();

        Assert.ThrowsExactly<ArgumentException>(() => builder.AddPolygon([Vector3.Zero, Vector3.UnitX], Red));
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddTriangle(Vector3.Zero, Vector3.UnitX, 2 * Vector3.UnitX, Red));
    }

    [TestMethod]
    public void Build_AppendsPrimitivesWithOffsetIndices()
    {
        var builder = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, Red);

        var mesh = builder.AddBox(new Vector3(5, 0, 0), Vector3.One, Red).Build();

        Assert.AreEqual(48, mesh.VertexCount);
        Assert.AreEqual(47, mesh.Indices.ToArray().Max());
        Assert.AreEqual(24, mesh.Indices[36]);
    }

    [TestMethod]
    public void Build_ReturnsSnapshotIndependentOfLaterAdds()
    {
        var builder = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, Red);
        var first = builder.Build();

        builder.AddBox(Vector3.One, Vector3.One, Red);

        Assert.AreEqual(24, first.VertexCount);
        Assert.AreEqual(48, builder.VertexCount);
    }

    [TestMethod]
    public void Mesh_VertexLayoutIsInterleavedPositionNormalColor()
    {
        var mesh = new MeshBuilder().AddTriangle(new(1, 2, 3), new(4, 2, 3), new(1, 5, 3), new(0.1f, 0.2f, 0.3f)).Build();

        Assert.AreEqual(9, Mesh.FloatsPerVertex);
        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f, 0f, 0f, 1f, 0.1f, 0.2f, 0.3f }, mesh.Vertices[..9].ToArray());
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(3)]
    public void Mesh_RejectsOutOfRangeVertexIndex(int index)
    {
        var mesh = new MeshBuilder().AddTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Red).Build();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => mesh.GetPosition(index));
    }

    private static (Vector3 Min, Vector3 Max) Bounds(Mesh mesh)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            min = Vector3.Min(min, mesh.GetPosition(i));
            max = Vector3.Max(max, mesh.GetPosition(i));
        }

        return (min, max);
    }
}
