using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>How the side wall of an extruded primitive (cylinder, prism) is shaded.</summary>
public enum SideShading
{
    /// <summary>Every side face gets its own normal: crisp edges, right for angular parts (the default).</summary>
    Flat,

    /// <summary>
    /// Each side-wall vertex gets the average of its two adjacent face normals, so the shader interpolates
    /// a curved surface (round parts look round). The end caps stay flat.
    /// </summary>
    Smooth,
}

/// <summary>
/// Builds vertex-colored <see cref="Mesh"/>es from primitives (the procedural low-poly look). Faces are
/// flat-shaded (every face gets its own vertices, so normals are per face) unless a primitive asks for
/// <see cref="SideShading.Smooth"/> side walls. All primitives are closed and wind counter-clockwise when
/// seen from outside.
/// </summary>
public sealed class MeshBuilder
{
    // Local extrusion space (profile in XY, extruded along Z) → cylinder space (axis along Y).
    private static readonly Matrix4x4 ZToYAxis = Matrix4x4.CreateRotationX(-MathF.PI / 2);

    private readonly List<float> _vertices = [];
    private readonly List<int> _indices = [];

    /// <summary>Number of vertices added so far.</summary>
    public int VertexCount => _vertices.Count / Mesh.FloatsPerVertex;

    /// <summary>Adds a triangle; <paramref name="a"/>, <paramref name="b"/>, <paramref name="c"/> wind counter-clockwise seen from the front.</summary>
    public MeshBuilder AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 color) => AddPolygon([a, b, c], color);

    /// <summary>Adds a planar, convex quad whose corners wind counter-clockwise seen from the front.</summary>
    public MeshBuilder AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color) => AddPolygon([a, b, c, d], color);

    /// <summary>
    /// Adds a planar, convex polygon (triangulated as a fan) whose corners wind counter-clockwise seen
    /// from the front. The face normal is derived from the first three corners.
    /// </summary>
    public MeshBuilder AddPolygon(ReadOnlySpan<Vector3> corners, Vector3 color)
    {
        if (corners.Length < 3)
        {
            throw new ArgumentException("A polygon needs at least three corners.", nameof(corners));
        }

        var cross = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
        if (cross.LengthSquared() <= 1e-12f)
        {
            throw new ArgumentException("The first three corners must not be collinear.", nameof(corners));
        }

        var normal = Vector3.Normalize(cross);
        var first = VertexCount;
        foreach (var corner in corners)
        {
            AddVertex(corner, normal, color);
        }

        for (var i = 1; i < corners.Length - 1; i++)
        {
            _indices.Add(first);
            _indices.Add(first + i);
            _indices.Add(first + i + 1);
        }

        return this;
    }

    /// <summary>Adds an axis-aligned box (24 vertices, 12 triangles).</summary>
    public MeshBuilder AddBox(Vector3 center, Vector3 size, Vector3 color)
    {
        RequirePositive(size.X, nameof(size));
        RequirePositive(size.Y, nameof(size));
        RequirePositive(size.Z, nameof(size));
        var hx = size.X / 2;
        var hy = size.Y / 2;
        ReadOnlySpan<Vector2> profile = [new(-hx, -hy), new(hx, -hy), new(hx, hy), new(-hx, hy)];
        return AddExtrusion(profile, size.Z, Matrix4x4.CreateTranslation(center), color, SideShading.Flat);
    }

    /// <summary>
    /// Adds a cylinder whose axis is parallel to Y, approximated by a prism with
    /// <paramref name="segments"/> side faces (4·n − 4 triangles; 6·n vertices when flat, 4·n when smooth).
    /// </summary>
    /// <param name="center">Center of the cylinder.</param>
    /// <param name="radius">Radius of the circle the profile's corners lie on.</param>
    /// <param name="height">Length along Y.</param>
    /// <param name="segments">Number of side faces (at least 3).</param>
    /// <param name="color">Vertex color.</param>
    /// <param name="sides"><see cref="SideShading.Smooth"/> gives radial side-wall normals (a round look).</param>
    public MeshBuilder AddCylinder(Vector3 center, float radius, float height, int segments, Vector3 color, SideShading sides = SideShading.Flat)
    {
        RequirePositive(radius, nameof(radius));
        RequirePositive(height, nameof(height));
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3);

        Span<Vector2> profile = segments <= 64 ? stackalloc Vector2[segments] : new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var angle = 2 * MathF.PI * i / segments;
            profile[i] = new Vector2(radius * MathF.Cos(angle), radius * MathF.Sin(angle));
        }

        return AddExtrusion(profile, height, ZToYAxis * Matrix4x4.CreateTranslation(center), color, sides);
    }

    /// <summary>
    /// Adds a wedge (right triangular prism) filling the box <paramref name="center"/> ± <paramref name="size"/>/2:
    /// full height at −X, sloping down to zero height at +X, extruded along Z (18 vertices, 8 triangles).
    /// </summary>
    public MeshBuilder AddWedge(Vector3 center, Vector3 size, Vector3 color)
    {
        RequirePositive(size.X, nameof(size));
        RequirePositive(size.Y, nameof(size));
        RequirePositive(size.Z, nameof(size));
        var hx = size.X / 2;
        var hy = size.Y / 2;
        ReadOnlySpan<Vector2> profile = [new(-hx, -hy), new(hx, -hy), new(-hx, hy)];
        return AddExtrusion(profile, size.Z, Matrix4x4.CreateTranslation(center), color, SideShading.Flat);
    }

    /// <summary>
    /// Adds a prism: the convex <paramref name="profile"/> (in the XY plane, counter-clockwise seen from +Z)
    /// extruded along Z by <paramref name="depth"/>, centered on <paramref name="center"/>.
    /// </summary>
    /// <param name="profile">Convex profile, counter-clockwise seen from +Z.</param>
    /// <param name="depth">Length along Z.</param>
    /// <param name="center">Offset of the profile's origin and the middle of the extrusion.</param>
    /// <param name="color">Vertex color.</param>
    /// <param name="sides">
    /// <see cref="SideShading.Smooth"/> averages the side-wall normals at each profile corner (radial for a
    /// regular polygon around its center), for round parts approximated by a polygon.
    /// </param>
    public MeshBuilder AddPrism(ReadOnlySpan<Vector2> profile, float depth, Vector3 center, Vector3 color, SideShading sides = SideShading.Flat)
    {
        RequirePositive(depth, nameof(depth));
        RequireConvexCounterClockwise(profile);
        return AddExtrusion(profile, depth, Matrix4x4.CreateTranslation(center), color, sides);
    }

    /// <summary>Creates the mesh from everything added so far. The builder can keep being used.</summary>
    public Mesh Build() => new([.. _vertices], [.. _indices]);

    // Extrudes a convex CCW profile along local Z, then applies a rigid transform (rotation +
    // translation). Normals are computed from the transformed corners, so they stay correct and the
    // winding stays outward (a proper rotation keeps orientation).
    private MeshBuilder AddExtrusion(ReadOnlySpan<Vector2> profile, float depth, Matrix4x4 transform, Vector3 color, SideShading sides)
    {
        var n = profile.Length;
        var half = depth / 2;
        Span<Vector3> front = n <= 64 ? stackalloc Vector3[n] : new Vector3[n];
        Span<Vector3> back = n <= 64 ? stackalloc Vector3[n] : new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            front[i] = Vector3.Transform(new Vector3(profile[i], half), transform);
            back[i] = Vector3.Transform(new Vector3(profile[i], -half), transform);
        }

        if (sides == SideShading.Smooth)
        {
            AddSmoothSideWall(profile, front, back, transform, color);
        }
        else
        {
            for (var i = 0; i < n; i++)
            {
                var j = (i + 1) % n;
                AddQuad(back[i], back[j], front[j], front[i], color);
            }
        }

        AddPolygon(front, color);
        back.Reverse();
        AddPolygon(back, color);
        return this;
    }

    // One shared back/front vertex pair per profile corner, so neighboring side faces share their normals.
    // A corner's normal is the average of the outward normals of the two profile edges meeting there.
    private void AddSmoothSideWall(ReadOnlySpan<Vector2> profile, ReadOnlySpan<Vector3> front, ReadOnlySpan<Vector3> back, Matrix4x4 transform, Vector3 color)
    {
        var n = profile.Length;
        var first = VertexCount;
        for (var i = 0; i < n; i++)
        {
            var previous = OutwardEdgeNormal(profile[(i + n - 1) % n], profile[i]);
            var next = OutwardEdgeNormal(profile[i], profile[(i + 1) % n]);
            var local = Vector2.Normalize(previous + next);
            var normal = Vector3.Normalize(Vector3.TransformNormal(new Vector3(local, 0), transform));
            AddVertex(back[i], normal, color);
            AddVertex(front[i], normal, color);
        }

        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            int backI = first + (2 * i), frontI = backI + 1, backJ = first + (2 * j), frontJ = backJ + 1;
            _indices.AddRange([backI, backJ, frontJ, backI, frontJ, frontI]);
        }
    }

    // Outward normal of the edge from → to of a counter-clockwise profile (the edge direction turned clockwise).
    private static Vector2 OutwardEdgeNormal(Vector2 from, Vector2 to)
    {
        var edge = Vector2.Normalize(to - from);
        return new Vector2(edge.Y, -edge.X);
    }

    private void AddVertex(Vector3 position, Vector3 normal, Vector3 color)
    {
        _vertices.Add(position.X);
        _vertices.Add(position.Y);
        _vertices.Add(position.Z);
        _vertices.Add(normal.X);
        _vertices.Add(normal.Y);
        _vertices.Add(normal.Z);
        _vertices.Add(color.X);
        _vertices.Add(color.Y);
        _vertices.Add(color.Z);
    }

    private static void RequirePositive(float value, string paramName)
    {
        if (!(value > 0) || float.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Must be a positive, finite number.");
        }
    }

    private static void RequireConvexCounterClockwise(ReadOnlySpan<Vector2> profile)
    {
        if (profile.Length < 3)
        {
            throw new ArgumentException("A profile needs at least three points.", nameof(profile));
        }

        for (var i = 0; i < profile.Length; i++)
        {
            var a = profile[i];
            var b = profile[(i + 1) % profile.Length];
            var c = profile[(i + 2) % profile.Length];
            var turn = ((b.X - a.X) * (c.Y - b.Y)) - ((b.Y - a.Y) * (c.X - b.X));
            if (turn <= 0)
            {
                throw new ArgumentException("The profile must be convex and wind counter-clockwise.", nameof(profile));
            }
        }
    }
}
