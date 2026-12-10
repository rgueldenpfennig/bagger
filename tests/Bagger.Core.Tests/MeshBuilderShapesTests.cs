using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

/// <summary>The detail primitives: <see cref="MeshBuilder.AddChamferedBox"/> and <see cref="MeshBuilder.AddSweptTube"/>.</summary>
[TestClass]
public sealed class MeshBuilderShapesTests
{
    private const float Tolerance = 1e-5f;
    private static readonly Vector3 Red = new(1, 0, 0);

    [TestMethod]
    public void AddChamferedBox_Has96VerticesAnd44Triangles()
    {
        var mesh = new MeshBuilder().AddChamferedBox(Vector3.Zero, Vector3.One, 0.1f, Red).Build();

        Assert.AreEqual(96, mesh.VertexCount, "6 faces · 4 + 12 bevels · 4 + 8 corners · 3.");
        Assert.AreEqual(44, mesh.TriangleCount, "6 · 2 + 12 · 2 + 8.");
    }

    [TestMethod]
    public void AddChamferedBox_IsClosedOutwardAndFlatShaded()
    {
        var center = new Vector3(1, 2, 3);

        var mesh = new MeshBuilder().AddChamferedBox(center, new Vector3(2, 1, 4), 0.2f, Red).Build();

        MeshAssert.All(mesh, center);
    }

    [TestMethod]
    public void AddChamferedBox_FacetNormalsAreFacesBevelsAndCorners()
    {
        var mesh = new MeshBuilder().AddChamferedBox(Vector3.Zero, new Vector3(2, 1, 4), 0.2f, Red).Build();

        var normals = Enumerable.Range(0, mesh.VertexCount).Select(mesh.GetNormal).ToArray();

        var axes = 0;
        var bevels = 0;
        var corners = 0;
        foreach (var signs in Signs())
        {
            // Every direction with one, two or three non-zero components of ±1 is a facet normal.
            var nonZero = (signs.X != 0 ? 1 : 0) + (signs.Y != 0 ? 1 : 0) + (signs.Z != 0 ? 1 : 0);
            var expected = Vector3.Normalize(signs);
            var count = normals.Count(n => Vector3.Distance(n, expected) < Tolerance);
            Assert.AreEqual(nonZero == 3 ? 3 : 4, count, $"Facet {signs}: one quad or one corner triangle.");
            _ = nonZero switch { 1 => axes++, 2 => bevels++, _ => corners++ };
        }

        Assert.AreEqual((6, 12, 8), (axes, bevels, corners));
    }

    [TestMethod]
    public void AddChamferedBox_SpansCenterPlusMinusHalfSizeAndCutsTheCorners()
    {
        var center = new Vector3(1, 2, 3);
        var size = new Vector3(2, 4, 6);
        const float Chamfer = 0.25f;

        var mesh = new MeshBuilder().AddChamferedBox(center, size, Chamfer, Red).Build();

        var positions = Enumerable.Range(0, mesh.VertexCount).Select(i => mesh.GetPosition(i) - center).ToArray();
        Assert.AreEqual(-size / 2, positions.Aggregate(Vector3.Min));
        Assert.AreEqual(size / 2, positions.Aggregate(Vector3.Max));
        foreach (var p in positions)
        {
            // Each vertex lies on exactly one of the six face planes, set back by the chamfer on the other two axes.
            var onFace = Vector3.Abs(p) - (size / 2);
            Assert.AreEqual(1, new[] { onFace.X, onFace.Y, onFace.Z }.Count(d => MathF.Abs(d) < Tolerance), $"Vertex {p} on one face plane.");
            Assert.AreEqual(2, new[] { onFace.X, onFace.Y, onFace.Z }.Count(d => MathF.Abs(d + Chamfer) < Tolerance), $"Vertex {p} set back by the chamfer.");
        }
    }

    [TestMethod]
    public void AddChamferedBox_FaceQuadsAreTheBoxShrunkByTheChamfer()
    {
        var mesh = new MeshBuilder().AddChamferedBox(Vector3.Zero, new Vector3(2, 1, 4), 0.2f, Red).Build();

        var top = Enumerable.Range(0, mesh.VertexCount).Where(i => mesh.GetNormal(i) == Vector3.UnitY).Select(mesh.GetPosition).ToHashSet();

        Assert.IsTrue(top.SetEquals([new(-0.8f, 0.5f, -1.8f), new(0.8f, 0.5f, -1.8f), new(0.8f, 0.5f, 1.8f), new(-0.8f, 0.5f, 1.8f)]), string.Join(", ", top));
    }

    [TestMethod]
    [DataRow(0.5f)]
    [DataRow(0.6f)]
    [DataRow(0f)]
    [DataRow(-0.1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AddChamferedBox_RejectsInvalidChamfer(float chamfer)
    {
        var builder = new MeshBuilder();

        // Half the smallest dimension (Y = 1) is 0.5: from there on the faces would vanish.
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddChamferedBox(Vector3.Zero, new Vector3(2, 1, 4), chamfer, Red));
        Assert.AreEqual(0, builder.VertexCount);
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AddChamferedBox_RejectsInvalidSize(float bad)
    {
        var builder = new MeshBuilder();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddChamferedBox(Vector3.Zero, new Vector3(bad, 1, 1), 0.1f, Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddChamferedBox(Vector3.Zero, new Vector3(1, bad, 1), 0.1f, Red));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => builder.AddChamferedBox(Vector3.Zero, new Vector3(1, 1, bad), 0.1f, Red));
        Assert.AreEqual(0, builder.VertexCount);
    }

    [TestMethod]
    [DataRow(3, 2)]
    [DataRow(12, 2)]
    [DataRow(12, 5)]
    [DataRow(100, 3)]
    public void AddSweptTube_CountsScaleWithSegmentsAndPathPoints(int segments, int points)
    {
        Vector3[] path = [.. Enumerable.Range(0, points).Select(i => new Vector3(i, 0, 0))];

        var open = new MeshBuilder().AddSweptTube(path, 0.1f, segments, Red).Build();
        var capped = new MeshBuilder().AddSweptTube(path, 0.1f, segments, Red, capped: true).Build();

        Assert.AreEqual(points * segments, open.VertexCount, "One shared ring per path point.");
        Assert.AreEqual(2 * segments * (points - 1), open.TriangleCount);
        Assert.AreEqual((points + 2) * segments, capped.VertexCount, "Plus a flat ring per cap.");
        Assert.AreEqual((2 * segments * (points - 1)) + (2 * (segments - 2)), capped.TriangleCount);
    }

    [TestMethod]
    public void AddSweptTube_StraightPathIsARoundCylinderWithRadialNormals()
    {
        var start = new Vector3(1, 2, 3);
        var direction = Vector3.Normalize(new Vector3(1, 2, -2));
        Vector3[] path = [start, start + direction, start + (3 * direction)];
        const float Radius = 0.2f;

        var mesh = new MeshBuilder().AddSweptTube(path, Radius, 16, Red).Build();

        for (var i = 0; i < mesh.VertexCount; i++)
        {
            var p = mesh.GetPosition(i);
            var onAxis = start + (Vector3.Dot(p - start, direction) * direction);
            var radial = (p - onAxis) / Radius;
            Assert.AreEqual(1f, radial.Length(), 1e-4f, $"Vertex {i} lies on the radius.");
            Assert.IsLessThan(1e-4f, Vector3.Distance(radial, mesh.GetNormal(i)), $"Vertex {i}: normal {mesh.GetNormal(i)} is not radial {radial}.");
        }
    }

    [TestMethod]
    public void AddSweptTube_StraightPathDoesNotTwist()
    {
        Vector3[] path = [Vector3.Zero, new(0, 0, 1), new(0, 0, 1.5f), new(0, 0, 4)];
        const int Segments = 8;

        var mesh = new MeshBuilder().AddSweptTube(path, 0.3f, Segments, Red).Build();

        for (var ring = 1; ring < path.Length; ring++)
        {
            for (var j = 0; j < Segments; j++)
            {
                var offset = mesh.GetPosition((ring * Segments) + j) - path[ring];
                Assert.IsLessThan(Tolerance, Vector3.Distance(mesh.GetPosition(j) - path[0], offset), $"Ring {ring}, vertex {j} is rotated.");
            }
        }
    }

    [TestMethod]
    public void AddSweptTube_StraightCappedTubeIsClosedAndOutward()
    {
        Vector3[] path = [new(0, 1, 0), new(2, 1, 0)];

        var mesh = new MeshBuilder().AddSweptTube(path, 0.25f, 12, Red, capped: true).Build();

        MeshAssert.AllSmooth(mesh, new Vector3(1, 1, 0));
    }

    [TestMethod]
    public void AddSweptTube_CapsAreFlatAndFaceAlongThePath()
    {
        Vector3[] path = [Vector3.Zero, new(1, 0, 0), new(1, 1, 0)];
        const int Segments = 10;

        var mesh = new MeshBuilder().AddSweptTube(path, 0.1f, Segments, Red, capped: true).Build();

        var first = path.Length * Segments;
        for (var i = 0; i < Segments; i++)
        {
            Assert.AreEqual(-Vector3.UnitX, mesh.GetNormal(first + i), "The start cap faces back along the first segment.");
            Assert.AreEqual(0f, mesh.GetPosition(first + i).X, Tolerance);
            Assert.AreEqual(Vector3.UnitY, mesh.GetNormal(first + Segments + i), "The end cap faces along the last segment.");
            Assert.AreEqual(1f, mesh.GetPosition(first + Segments + i).Y, Tolerance);
        }
    }

    [TestMethod]
    public void AddSweptTube_IsOpenByDefault()
    {
        Vector3[] path = [Vector3.Zero, new(1, 0, 0)];
        const int Segments = 6;

        var mesh = new MeshBuilder().AddSweptTube(path, 0.1f, Segments, Red).Build();

        var edges = DirectedEdges(mesh);
        var boundary = edges.Count(e => !edges.Contains((e.To, e.From)));
        Assert.AreEqual(2 * Segments, boundary, "Both ends are open rings (they sit inside fittings).");
    }

    [TestMethod]
    public void AddSweptTube_BentPathKeepsTheRadiusOnEverySegment()
    {
        var path = BentPath();
        const float Radius = 0.15f;
        const int Segments = 12;

        var mesh = new MeshBuilder().AddSweptTube(path, Radius, Segments, Red).Build();

        // Each ring lies on the cylinders of its adjacent segments: mitered joints, no pinching.
        for (var ring = 0; ring < path.Length; ring++)
        {
            for (var j = 0; j < Segments; j++)
            {
                var p = mesh.GetPosition((ring * Segments) + j);
                if (ring > 0)
                {
                    Assert.AreEqual(Radius, DistanceToLine(p, path[ring - 1], path[ring]), 1e-4f, $"Ring {ring}, vertex {j} (incoming).");
                }

                if (ring < path.Length - 1)
                {
                    Assert.AreEqual(Radius, DistanceToLine(p, path[ring], path[ring + 1]), 1e-4f, $"Ring {ring}, vertex {j} (outgoing).");
                }
            }
        }
    }

    [TestMethod]
    public void AddSweptTube_BentPathFramesStayContinuous()
    {
        // Parallel transport: every lengthwise edge runs parallel to its path segment, so the tube
        // neither twists nor flips at the S-bend's inflection (where Frenet frames would flip).
        var path = BentPath();
        const int Segments = 12;

        var mesh = new MeshBuilder().AddSweptTube(path, 0.15f, Segments, Red).Build();

        for (var s = 0; s < path.Length - 1; s++)
        {
            var direction = Vector3.Normalize(path[s + 1] - path[s]);
            for (var j = 0; j < Segments; j++)
            {
                var edge = mesh.GetPosition(((s + 1) * Segments) + j) - mesh.GetPosition((s * Segments) + j);
                Assert.AreEqual(1f, Vector3.Dot(Vector3.Normalize(edge), direction), 1e-5f, $"Segment {s}, edge {j} is twisted.");
            }
        }
    }

    [TestMethod]
    public void AddSweptTube_BentPathHasSmoothOutwardNormals()
    {
        var path = BentPath();
        const int Segments = 12;

        var mesh = new MeshBuilder().AddSweptTube(path, 0.15f, Segments, Red).Build();

        MeshAssert.HasUnitNormals(mesh);
        var indices = mesh.Indices;
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            var (a, b, c) = (indices[3 * t], indices[(3 * t) + 1], indices[(3 * t) + 2]);
            var pa = mesh.GetPosition(a);
            var geometric = Vector3.Normalize(Vector3.Cross(mesh.GetPosition(b) - pa, mesh.GetPosition(c) - pa));
            var segment = t / (2 * Segments);
            var centroid = (pa + mesh.GetPosition(b) + mesh.GetPosition(c)) / 3;
            var outward = centroid - ClosestOnSegment(centroid, path[segment], path[segment + 1]);
            Assert.IsGreaterThan(0f, Vector3.Dot(geometric, outward), $"Triangle {t} faces inward.");
            foreach (var vertex in (int[])[a, b, c])
            {
                Assert.IsGreaterThan(0f, Vector3.Dot(geometric, mesh.GetNormal(vertex)), $"Triangle {t}: vertex {vertex} normal points inward.");
            }
        }

        // At a joint the normal is shared by both segments' quads: smooth, not one per face.
        var joint = mesh.GetNormal(Segments);
        var tangent = Vector3.Normalize(Vector3.Normalize(path[1] - path[0]) + Vector3.Normalize(path[2] - path[1]));
        Assert.AreEqual(0f, Vector3.Dot(joint, tangent), 1e-5f, "A joint normal is perpendicular to the averaged tangent.");
    }

    [TestMethod]
    public void AddSweptTube_BentCappedTubeIsClosed()
    {
        var mesh = new MeshBuilder().AddSweptTube(BentPath(), 0.15f, 12, Red, capped: true).Build();

        MeshAssert.IsClosed(mesh);
    }

    [TestMethod]
    public void AddSweptTube_VerticalStartGetsAFrameToo()
    {
        Vector3[] path = [Vector3.Zero, new(0, 2, 0), new(1, 2, 0)];

        var mesh = new MeshBuilder().AddSweptTube(path, 0.1f, 8, Red, capped: true).Build();

        MeshAssert.HasUnitNormals(mesh);
        MeshAssert.IsClosed(mesh);
        for (var j = 0; j < 8; j++)
        {
            Assert.AreEqual(0f, mesh.GetPosition(j).Y, Tolerance, "The start ring lies across the vertical segment.");
        }
    }

    [TestMethod]
    public void AddSweptTube_RejectsDegeneratePaths()
    {
        var builder = new MeshBuilder();
        var p = new Vector3(1, 2, 3);

        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([p], 0.1f, 8, Red), "One point.");
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([p, p], 0.1f, 8, Red), "Repeated point.");
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([Vector3.Zero, Vector3.UnitX, Vector3.UnitX, 2 * Vector3.UnitX], 0.1f, 8, Red), "Repeated inner point.");
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([Vector3.Zero, Vector3.UnitX, Vector3.Zero], 0.1f, 8, Red), "Folds back on itself.");
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([Vector3.Zero, new(float.NaN, 0, 0)], 0.1f, 8, Red), "Not a number.");
        Assert.ThrowsExactly<ArgumentException>(() => builder.AddSweptTube([Vector3.Zero, new(float.PositiveInfinity, 0, 0)], 0.1f, 8, Red), "Infinite.");
        Assert.AreEqual(0, builder.VertexCount);
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(-0.1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void AddSweptTube_RejectsInvalidRadius(float radius)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new MeshBuilder().AddSweptTube([Vector3.Zero, Vector3.UnitX], radius, 8, Red));
    }

    [TestMethod]
    public void AddSweptTube_RejectsFewerThanThreeSegments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new MeshBuilder().AddSweptTube([Vector3.Zero, Vector3.UnitX], 0.1f, 2, Red));
    }

    // A hose-like S-bend in 3D: up, across with an inflection, then down at an angle.
    private static Vector3[] BentPath() =>
        [new(0, 0, 0), new(0, 1, 0), new(0.5f, 1.6f, 0.2f), new(1.5f, 1.8f, 0.2f), new(2.2f, 1.4f, -0.3f), new(2.4f, 0.5f, -0.3f)];

    private static IEnumerable<Vector3> Signs()
    {
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                for (var z = -1; z <= 1; z++)
                {
                    if (x != 0 || y != 0 || z != 0)
                    {
                        yield return new Vector3(x, y, z);
                    }
                }
            }
        }
    }

    private static HashSet<(Vector3 From, Vector3 To)> DirectedEdges(Mesh mesh)
    {
        var edges = new HashSet<(Vector3, Vector3)>();
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            for (var e = 0; e < 3; e++)
            {
                edges.Add((mesh.GetPosition(mesh.Indices[(3 * t) + e]), mesh.GetPosition(mesh.Indices[(3 * t) + ((e + 1) % 3)])));
            }
        }

        return edges;
    }

    private static float DistanceToLine(Vector3 p, Vector3 a, Vector3 b)
    {
        var direction = Vector3.Normalize(b - a);
        var offset = p - a;
        return (offset - (Vector3.Dot(offset, direction) * direction)).Length();
    }

    private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return a + (t * ab);
    }
}
