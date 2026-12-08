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
    [DataRow(3)]
    [DataRow(24)]
    [DataRow(100)]
    public void AddCylinder_Smooth_SharesSideVerticesAndKeepsTheTriangles(int segments)
    {
        var mesh = new MeshBuilder().AddCylinder(Vector3.Zero, 0.5f, 2f, segments, Red, SideShading.Smooth).Build();

        Assert.AreEqual(4 * segments, mesh.VertexCount, "2·n shared side vertices + n per cap.");
        Assert.AreEqual((4 * segments) - 4, mesh.TriangleCount, "Same triangles as the flat cylinder.");
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(24)]
    [DataRow(100)]
    public void AddCylinder_Smooth_IsClosedAndOutward(int segments)
    {
        var center = new Vector3(-1, 0.5f, 2);

        var mesh = new MeshBuilder().AddCylinder(center, 0.5f, 2f, segments, Red, SideShading.Smooth).Build();

        MeshAssert.AllSmooth(mesh, center);
    }

    [TestMethod]
    public void AddCylinder_Smooth_SideNormalsAreUnitRadialAndCapsStayFlat()
    {
        var center = new Vector3(1, 2, 3);
        const float Radius = 0.5f;
        const float Height = 2f;

        var mesh = new MeshBuilder().AddCylinder(center, Radius, Height, 24, Red, SideShading.Smooth).Build();

        var side = 0;
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            var offset = mesh.GetPosition(i) - center;
            var normal = mesh.GetNormal(i);
            Assert.AreEqual(1f, normal.Length(), 1e-5f, $"Vertex {i}: unit normal.");
            if (i < 2 * 24)
            {
                side++;
                var radial = Vector3.Normalize(new Vector3(offset.X, 0, offset.Z));
                Assert.IsLessThan(1e-5f, Vector3.Distance(radial, normal), $"Side vertex {i}: normal {normal} is not radial {radial}.");
            }
            else
            {
                var expected = MathF.Sign(offset.Y) * Vector3.UnitY;
                Assert.AreEqual(Height / 2, MathF.Abs(offset.Y), 1e-5f, $"Cap vertex {i} lies on a cap.");
                Assert.AreEqual(expected, normal, $"Cap vertex {i}: the caps stay flat.");
            }
        }

        Assert.AreEqual(48, side);
    }

    [TestMethod]
    public void AddCylinder_Flat_IsStillTheDefault()
    {
        var flat = new MeshBuilder().AddCylinder(Vector3.Zero, 0.5f, 2f, 12, Red).Build();
        var explicitFlat = new MeshBuilder().AddCylinder(Vector3.Zero, 0.5f, 2f, 12, Red, SideShading.Flat).Build();

        CollectionAssert.AreEqual(explicitFlat.Vertices.ToArray(), flat.Vertices.ToArray());
        MeshAssert.All(flat, Vector3.Zero);
    }

    [TestMethod]
    public void AddPrism_Smooth_RoundProfileOffCenterGetsNormalsRadialToItsCenter()
    {
        // A round part as ExcavatorMeshes builds it: a regular polygon around a 2D center, extruded along Z.
        var circle = new Vector2(2, 1);
        Vector2[] profile = [.. Enumerable.Range(0, 24).Select(i => circle + (0.3f * new Vector2(MathF.Cos(i * MathF.PI / 12), MathF.Sin(i * MathF.PI / 12))))];
        var offset = new Vector3(0, 0, 4);

        var mesh = new MeshBuilder().AddPrism(profile, 0.5f, offset, Red, SideShading.Smooth).Build();

        MeshAssert.AllSmooth(mesh, new Vector3(circle, 0) + offset);
        for (var i = 0; i < 2 * profile.Length; i++)
        {
            var p = mesh.GetPosition(i);
            var radial = Vector3.Normalize(new Vector3(new Vector2(p.X, p.Y) - circle, 0));
            Assert.IsLessThan(1e-5f, Vector3.Distance(radial, mesh.GetNormal(i)), $"Side vertex {i}.");
        }

        for (var i = 2 * profile.Length; i < mesh.VertexCount; i++)
        {
            Assert.AreEqual(1f, MathF.Abs(mesh.GetNormal(i).Z), 1e-6f, $"Cap vertex {i} is flat (±Z).");
        }
    }

    [TestMethod]
    public void AddPrism_Smooth_CornerNormalIsTheAverageOfItsTwoFaces()
    {
        // Right triangle: at the corner (0, 0) the faces point −Y (bottom edge) and −X (left edge).
        Vector2[] triangle = [new(0, 0), new(1, 0), new(0, 1)];

        var mesh = new MeshBuilder().AddPrism(triangle, 1f, Vector3.Zero, Red, SideShading.Smooth).Build();

        var expected = Vector3.Normalize(new Vector3(-1, -1, 0));
        Assert.IsLessThan(1e-6f, Vector3.Distance(expected, mesh.GetNormal(0)), "Back vertex of corner 0.");
        Assert.IsLessThan(1e-6f, Vector3.Distance(expected, mesh.GetNormal(1)), "Front vertex of corner 0.");
        MeshAssert.AllSmooth(mesh, new Vector3(0.25f, 0.25f, 0));
    }

    [TestMethod]
    public void AddPrism_Smooth_StillRejectsClockwiseProfiles()
    {
        Vector2[] clockwise = [new(0, 0), new(0, 1), new(1, 0)];

        Assert.ThrowsExactly<ArgumentException>(() => new MeshBuilder().AddPrism(clockwise, 1, Vector3.Zero, Red, SideShading.Smooth));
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
