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
/// <see cref="SideShading.Smooth"/> side walls. All primitives wind counter-clockwise when seen from outside
/// and are closed, except a swept tube without caps.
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

    /// <summary>
    /// Adds an axis-aligned box whose 12 edges are beveled by <paramref name="chamfer"/>, so they catch the
    /// light: 6 faces (the box's faces shrunk by the chamfer), 12 bevel strips at 45° and 8 corner triangles.
    /// Every facet is flat-shaded with its own normal: 96 vertices (6·4 + 12·4 + 8·3), 44 triangles
    /// (6·2 + 12·2 + 8).
    /// </summary>
    /// <param name="center">Center of the box.</param>
    /// <param name="size">Full extent along X, Y and Z (each positive).</param>
    /// <param name="chamfer">How far each bevel cuts into the faces it joins; positive and less than half the smallest size.</param>
    /// <param name="color">Vertex color.</param>
    public MeshBuilder AddChamferedBox(Vector3 center, Vector3 size, float chamfer, Vector3 color)
    {
        RequirePositive(size.X, nameof(size));
        RequirePositive(size.Y, nameof(size));
        RequirePositive(size.Z, nameof(size));
        RequirePositive(chamfer, nameof(chamfer));
        var half = size / 2;
        var smallest = MathF.Min(half.X, MathF.Min(half.Y, half.Z));
        if (chamfer >= smallest)
        {
            throw new ArgumentOutOfRangeException(nameof(chamfer), chamfer, "Must be less than half the smallest size.");
        }

        // The box's corner region around the sign vector s is cut off by facets through three points,
        // one per face plane: Point(s, k) lies on the face plane of axis k, set back by the chamfer on the
        // other two axes. Faces, bevels and corner triangles all connect such points.
        var inner = half - new Vector3(chamfer);
        Vector3 Point(Vector3 signs, int axis)
        {
            var offset = inner;
            offset[axis] = half[axis];
            return center + (signs * offset);
        }

        Span<Vector3> quad = stackalloc Vector3[4];
        for (var axis = 0; axis < 3; axis++)
        {
            var (u, v) = ((axis + 1) % 3, (axis + 2) % 3);
            foreach (var side in (ReadOnlySpan<float>)[1f, -1f])
            {
                // Face of this axis: its four corners, one per sign combination of the other two axes.
                ReadOnlySpan<Vector2> around = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];
                for (var i = 0; i < 4; i++)
                {
                    quad[i] = Point(Signs(axis, side, u, around[i].X, v, around[i].Y), axis);
                }

                AddFacet(quad, Signs(axis, side, u, 0, v, 0), color);
            }

            // Bevels along this axis: one per sign combination of the other two axes, between their faces.
            foreach (var (su, sv) in (ReadOnlySpan<(float, float)>)[(1, 1), (-1, 1), (-1, -1), (1, -1)])
            {
                var back = Signs(axis, -1, u, su, v, sv);
                var front = Signs(axis, 1, u, su, v, sv);
                quad[0] = Point(back, u);
                quad[1] = Point(front, u);
                quad[2] = Point(front, v);
                quad[3] = Point(back, v);
                AddFacet(quad, Signs(axis, 0, u, su, v, sv), color);
            }
        }

        Span<Vector3> triangle = stackalloc Vector3[3];
        for (var corner = 0; corner < 8; corner++)
        {
            var signs = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            for (var axis = 0; axis < 3; axis++)
            {
                triangle[axis] = Point(signs, axis);
            }

            AddFacet(triangle, signs, color);
        }

        return this;
    }

    /// <summary>
    /// Adds a round tube of constant <paramref name="radius"/> swept along a piecewise-linear
    /// <paramref name="path"/> (hydraulic hoses). Each straight piece is an exact cylinder; at an inner
    /// point the two pieces meet in a mitered joint (the plane halfway between them). The cross-section
    /// is carried along by parallel transport, so it does not twist on straight runs or flip at
    /// inflections. The side wall is smooth-shaded around its circumference and shares one ring of
    /// <paramref name="segments"/> vertices per path point: n·m vertices and 2·n·(m − 1) triangles for
    /// m points; caps add 2·n vertices and 2·(n − 2) triangles.
    /// </summary>
    /// <param name="path">At least two points; consecutive points differ and no joint turns fully back.</param>
    /// <param name="radius">Tube radius.</param>
    /// <param name="segments">Vertices around the circumference (at least 3).</param>
    /// <param name="color">Vertex color.</param>
    /// <param name="capped">
    /// Closes both ends with flat caps. Off by default: hose ends usually sit inside fittings.
    /// </param>
    public MeshBuilder AddSweptTube(ReadOnlySpan<Vector3> path, float radius, int segments, Vector3 color, bool capped = false)
    {
        RequirePositive(radius, nameof(radius));
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3);
        var directions = PathDirections(path);

        // One frame (normal, binormal) per straight piece; each is the previous one rotated by the
        // smallest rotation that turns the previous direction into this one (parallel transport).
        var normals = new Vector3[directions.Length];
        normals[0] = StartNormal(directions[0]);
        for (var s = 1; s < directions.Length; s++)
        {
            var axis = Vector3.Cross(directions[s - 1], directions[s]);
            var rotated = axis.LengthSquared() > 1e-12f
                ? Vector3.Transform(normals[s - 1], Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(directions[s - 1], directions[s]), -1f, 1f))))
                : normals[s - 1];
            normals[s] = Vector3.Normalize(rotated - (Vector3.Dot(rotated, directions[s]) * directions[s]));
        }

        var first = VertexCount;
        Span<Vector3> ring = segments <= 64 ? stackalloc Vector3[segments] : new Vector3[segments];
        Span<Vector3> startRing = segments <= 64 ? stackalloc Vector3[segments] : new Vector3[segments];
        for (var k = 0; k < path.Length; k++)
        {
            // Frame of the piece arriving at this point (the first piece at the start) and of the one leaving it.
            var incoming = Math.Max(k - 1, 0);
            var outgoing = Math.Min(k, directions.Length - 1);
            var tangent = Vector3.Normalize(directions[incoming] + directions[outgoing]);
            for (var j = 0; j < segments; j++)
            {
                var angle = 2 * MathF.PI * j / segments;
                var (sin, cos) = MathF.SinCos(angle);
                var radialIn = (cos * normals[incoming]) + (sin * Vector3.Cross(directions[incoming], normals[incoming]));
                var radialOut = (cos * normals[outgoing]) + (sin * Vector3.Cross(directions[outgoing], normals[outgoing]));

                // Slide the incoming circle along its piece onto the miter plane: an ellipse that both
                // pieces' cylinders pass through (identical to sliding the outgoing circle back).
                var offset = radius * radialIn;
                var position = path[k] + offset - (directions[incoming] * (Vector3.Dot(offset, tangent) / Vector3.Dot(directions[incoming], tangent)));
                ring[j] = position;
                AddVertex(position, Vector3.Normalize(radialIn + radialOut), color);
            }

            if (k == 0)
            {
                ring.CopyTo(startRing);
            }
        }

        for (var s = 0; s < directions.Length; s++)
        {
            var back = first + (s * segments);
            var front = back + segments;
            for (var j = 0; j < segments; j++)
            {
                var next = (j + 1) % segments;
                _indices.AddRange([back + j, back + next, front + next, back + j, front + next, front + j]);
            }
        }

        if (capped)
        {
            // Rings run counter-clockwise seen along the path: the end cap faces forward as is, the start cap reversed.
            startRing.Reverse();
            AddPolygon(startRing, color);
            AddPolygon(ring, color);
        }

        return this;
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

    // A sign vector with the given signs on three distinct axes.
    private static Vector3 Signs(int a, float sa, int b, float sb, int c, float sc)
    {
        var signs = Vector3.Zero;
        signs[a] = sa;
        signs[b] = sb;
        signs[c] = sc;
        return signs;
    }

    // Adds a planar convex facet, winding it so it faces the outward direction (corners in either order).
    private void AddFacet(Span<Vector3> corners, Vector3 outward, Vector3 color)
    {
        if (Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), outward) < 0)
        {
            corners.Reverse();
        }

        AddPolygon(corners, color);
    }

    // Unit direction of each straight piece of a sweep path; validates the path.
    private static Vector3[] PathDirections(ReadOnlySpan<Vector3> path)
    {
        if (path.Length < 2)
        {
            throw new ArgumentException("A path needs at least two points.", nameof(path));
        }

        var directions = new Vector3[path.Length - 1];
        for (var s = 0; s < directions.Length; s++)
        {
            var step = path[s + 1] - path[s];
            var length = step.Length();
            if (!(length > 1e-6f) || float.IsInfinity(length))
            {
                throw new ArgumentException($"Path points {s} and {s + 1} must be finite and distinct.", nameof(path));
            }

            directions[s] = step / length;
            if (s > 0 && Vector3.Dot(directions[s - 1], directions[s]) <= -1 + 1e-6f)
            {
                throw new ArgumentException($"The path turns back on itself at point {s}.", nameof(path));
            }
        }

        return directions;
    }

    // A deterministic unit normal for the first piece: up, unless the piece is (nearly) vertical.
    private static Vector3 StartNormal(Vector3 direction)
    {
        var reference = MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        return Vector3.Normalize(reference - (Vector3.Dot(reference, direction) * direction));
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
