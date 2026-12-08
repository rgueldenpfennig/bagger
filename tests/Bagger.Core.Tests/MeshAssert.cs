using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

/// <summary>Geometric invariants every primitive must satisfy.</summary>
internal static class MeshAssert
{
    private const float Tolerance = 1e-4f;

    /// <summary>All normals have unit length.</summary>
    public static void HasUnitNormals(Mesh mesh)
    {
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            Assert.AreEqual(1f, mesh.GetNormal(i).Length(), Tolerance, $"Normal of vertex {i} is not unit length.");
        }
    }

    /// <summary>
    /// Each triangle's geometric normal (from its counter-clockwise winding) matches its vertex normals
    /// (flat shading) and points away from <paramref name="interior"/> (a point inside the convex mesh).
    /// </summary>
    public static void WindsOutward(Mesh mesh, Vector3 interior)
    {
        var indices = mesh.Indices;
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            var (a, b, c) = (indices[3 * t], indices[(3 * t) + 1], indices[(3 * t) + 2]);
            var pa = mesh.GetPosition(a);
            var geometric = Vector3.Normalize(Vector3.Cross(mesh.GetPosition(b) - pa, mesh.GetPosition(c) - pa));
            foreach (var vertex in (int[])[a, b, c])
            {
                Assert.IsLessThan(Tolerance, Vector3.Distance(geometric, mesh.GetNormal(vertex)), $"Triangle {t}: vertex {vertex} normal is not the face normal.");
            }

            Assert.IsGreaterThan(0f, Vector3.Dot(geometric, pa - interior), $"Triangle {t} faces inward.");
        }
    }

    /// <summary>
    /// Each triangle's geometric normal points away from <paramref name="interior"/>, and its vertex normals lean
    /// the same way (smooth shading: vertex normals differ from the face normal by less than 90°).
    /// </summary>
    public static void FacesOutward(Mesh mesh, Vector3 interior)
    {
        var indices = mesh.Indices;
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            var (a, b, c) = (indices[3 * t], indices[(3 * t) + 1], indices[(3 * t) + 2]);
            var pa = mesh.GetPosition(a);
            var geometric = Vector3.Normalize(Vector3.Cross(mesh.GetPosition(b) - pa, mesh.GetPosition(c) - pa));
            Assert.IsGreaterThan(0f, Vector3.Dot(geometric, pa - interior), $"Triangle {t} faces inward.");
            foreach (var vertex in (int[])[a, b, c])
            {
                Assert.IsGreaterThan(0f, Vector3.Dot(geometric, mesh.GetNormal(vertex)), $"Triangle {t}: vertex {vertex} normal points inward.");
            }
        }
    }

    /// <summary>
    /// The surface is closed (watertight) and consistently oriented: every directed edge (by position)
    /// occurs exactly once and its reverse exactly once.
    /// </summary>
    public static void IsClosed(Mesh mesh)
    {
        var edges = new Dictionary<(Key From, Key To), int>();
        var indices = mesh.Indices;
        for (var t = 0; t < mesh.TriangleCount; t++)
        {
            for (var e = 0; e < 3; e++)
            {
                var from = Key.Of(mesh.GetPosition(indices[(3 * t) + e]));
                var to = Key.Of(mesh.GetPosition(indices[(3 * t) + ((e + 1) % 3)]));
                edges[(from, to)] = edges.GetValueOrDefault((from, to)) + 1;
            }
        }

        foreach (var ((from, to), count) in edges)
        {
            Assert.AreEqual(1, count, $"Directed edge {from}→{to} is used {count} times.");
            Assert.AreEqual(1, edges.GetValueOrDefault((to, from)), $"Edge {from}→{to} has no opposite edge (hole).");
        }
    }

    /// <summary>Unit normals, flat shading, outward winding and a closed surface.</summary>
    public static void All(Mesh mesh, Vector3 interior)
    {
        HasUnitNormals(mesh);
        WindsOutward(mesh, interior);
        IsClosed(mesh);
    }

    /// <summary>Unit normals, outward winding and a closed surface; vertex normals may be smoothed.</summary>
    public static void AllSmooth(Mesh mesh, Vector3 interior)
    {
        HasUnitNormals(mesh);
        FacesOutward(mesh, interior);
        IsClosed(mesh);
    }

    private readonly record struct Key(int X, int Y, int Z)
    {
        public static Key Of(Vector3 p) =>
            new((int)MathF.Round(p.X / Tolerance), (int)MathF.Round(p.Y / Tolerance), (int)MathF.Round(p.Z / Tolerance));
    }
}
