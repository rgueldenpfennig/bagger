using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Soil;

/// <summary>
/// A convex volume in world space that cuts soil, e.g. the inside of a bucket. Shapes know nothing about how soil is
/// stored: a heightfield asks for vertical spans, a voxel grid could ask <see cref="Contains"/> per cell.
/// </summary>
public interface IToolShape
{
    /// <summary>The smallest axis-aligned world box containing the shape.</summary>
    BoundingBox Bounds { get; }

    /// <summary>True if <paramref name="point"/> lies inside the shape or on its surface.</summary>
    bool Contains(Vector3 point);

    /// <summary>
    /// Where the vertical line through (<paramref name="x"/>, <paramref name="z"/>) passes through the shape. Shapes
    /// are convex, so that is a single span from <paramref name="bottom"/> to <paramref name="top"/>.
    /// </summary>
    /// <returns>False if the line misses the shape.</returns>
    bool TryGetVerticalSpan(float x, float z, out float bottom, out float top);
}

/// <summary>A box of any orientation.</summary>
/// <param name="Center">World position of the box's center.</param>
/// <param name="HalfExtents">Half the edge lengths along the box's own X, Y and Z axes (non-negative).</param>
/// <param name="Rotation">Box frame → world rotation (unit quaternion).</param>
public sealed record OrientedBox(Vector3 Center, Vector3 HalfExtents, Quaternion Rotation) : IToolShape
{
    // A line inside a slab this thin counts as parallel to it.
    private const float Parallel = 1e-7f;

    /// <summary>An axis-aligned box from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public static OrientedBox AxisAligned(Vector3 min, Vector3 max) => new((min + max) / 2, (max - min) / 2, Quaternion.Identity);

    /// <summary>
    /// This box moved by the rigid <paramref name="transform"/> (rotation and translation, no scale), e.g. from a tool's
    /// frame into world space.
    /// </summary>
    public OrientedBox Transform(in Matrix4x4 transform) =>
        new(Vector3.Transform(Center, transform), HalfExtents, Quaternion.Normalize(Quaternion.Concatenate(Rotation, Quaternion.CreateFromRotationMatrix(transform))));

    /// <inheritdoc />
    public BoundingBox Bounds
    {
        get
        {
            var rotation = Matrix4x4.CreateFromQuaternion(Rotation);
            var extent = (Vector3.Abs(new Vector3(rotation.M11, rotation.M12, rotation.M13)) * HalfExtents.X)
                + (Vector3.Abs(new Vector3(rotation.M21, rotation.M22, rotation.M23)) * HalfExtents.Y)
                + (Vector3.Abs(new Vector3(rotation.M31, rotation.M32, rotation.M33)) * HalfExtents.Z);
            return new BoundingBox(Center - extent, Center + extent);
        }
    }

    /// <inheritdoc />
    public bool Contains(Vector3 point)
    {
        var local = ToLocal(point - Center);
        return MathF.Abs(local.X) <= HalfExtents.X && MathF.Abs(local.Y) <= HalfExtents.Y && MathF.Abs(local.Z) <= HalfExtents.Z;
    }

    /// <inheritdoc />
    public bool TryGetVerticalSpan(float x, float z, out float bottom, out float top)
    {
        // Slab test in the box frame on the line origin + t · up.
        var origin = ToLocal(new Vector3(x, 0, z) - Center);
        var direction = ToLocal(Vector3.UnitY);
        bottom = float.NegativeInfinity;
        top = float.PositiveInfinity;
        for (var axis = 0; axis < 3; axis++)
        {
            var o = origin[axis];
            var d = direction[axis];
            var half = HalfExtents[axis];
            if (MathF.Abs(d) < Parallel)
            {
                if (MathF.Abs(o) > half)
                {
                    return false;
                }

                continue;
            }

            var t0 = (-half - o) / d;
            var t1 = (half - o) / d;
            bottom = MathF.Max(bottom, MathF.Min(t0, t1));
            top = MathF.Min(top, MathF.Max(t0, t1));
        }

        return bottom <= top;
    }

    private Vector3 ToLocal(Vector3 offset) => Vector3.Transform(offset, Quaternion.Conjugate(Rotation));
}

/// <summary>All points within <paramref name="Radius"/> of the segment from <paramref name="A"/> to <paramref name="B"/>.</summary>
/// <param name="A">One end of the axis.</param>
/// <param name="B">The other end of the axis (may equal <paramref name="A"/>: a sphere).</param>
/// <param name="Radius">Radius in meters (non-negative).</param>
public sealed record Capsule(Vector3 A, Vector3 B, float Radius) : IToolShape
{
    /// <inheritdoc />
    public BoundingBox Bounds => new(Vector3.Min(A, B) - new Vector3(Radius), Vector3.Max(A, B) + new Vector3(Radius));

    /// <inheritdoc />
    public bool Contains(Vector3 point) => Vector3.DistanceSquared(point, ClosestOnAxis(point)) <= Radius * Radius;

    /// <inheritdoc />
    public bool TryGetVerticalSpan(float x, float z, out float bottom, out float top)
    {
        // The capsule is the union of both end spheres and the cylinder between them; the spans overlap because the
        // capsule is convex, so the union is one span.
        bottom = float.PositiveInfinity;
        top = float.NegativeInfinity;
        AddSphere(A, x, z, ref bottom, ref top);
        AddSphere(B, x, z, ref bottom, ref top);
        AddCylinder(x, z, ref bottom, ref top);
        return bottom <= top;
    }

    private Vector3 ClosestOnAxis(Vector3 point)
    {
        var axis = B - A;
        var lengthSquared = axis.LengthSquared();
        var t = lengthSquared > 0 ? Math.Clamp(Vector3.Dot(point - A, axis) / lengthSquared, 0f, 1f) : 0f;
        return A + (axis * t);
    }

    private void AddSphere(Vector3 center, float x, float z, ref float bottom, ref float top)
    {
        var dx = x - center.X;
        var dz = z - center.Z;
        var remaining = (Radius * Radius) - (dx * dx) - (dz * dz);
        if (remaining >= 0)
        {
            var half = MathF.Sqrt(remaining);
            bottom = MathF.Min(bottom, center.Y - half);
            top = MathF.Max(top, center.Y + half);
        }
    }

    // The infinite cylinder around the axis, cut by the planes through A and B perpendicular to it.
    private void AddCylinder(float x, float z, ref float bottom, ref float top)
    {
        var axis = B - A;
        var length = axis.Length();
        if (length <= 0)
        {
            return;
        }

        var d = axis / length;
        var o = new Vector3(x, 0, z) - A;

        // The line o + t · up stays between the end planes while 0 ≤ (o + t · up) · d ≤ length.
        var low = float.NegativeInfinity;
        var high = float.PositiveInfinity;
        var along = Vector3.Dot(o, d);
        if (MathF.Abs(d.Y) > 1e-7f)
        {
            var t0 = -along / d.Y;
            var t1 = (length - along) / d.Y;
            low = MathF.Min(t0, t1);
            high = MathF.Max(t0, t1);
        }
        else if (along < 0 || along > length)
        {
            return;
        }

        // Distance to the axis: |p + t · q| ≤ r with p, q the parts of o and up perpendicular to the axis.
        var p = o - (along * d);
        var q = Vector3.UnitY - (d.Y * d);
        var a = q.LengthSquared();
        var b = 2 * Vector3.Dot(p, q);
        var c = p.LengthSquared() - (Radius * Radius);
        if (a < 1e-12f)
        {
            // A vertical axis: the line is either inside the cylinder everywhere or nowhere.
            if (c > 0)
            {
                return;
            }
        }
        else
        {
            var discriminant = (b * b) - (4 * a * c);
            if (discriminant < 0)
            {
                return;
            }

            var root = MathF.Sqrt(discriminant);
            low = MathF.Max(low, (-b - root) / (2 * a));
            high = MathF.Min(high, (-b + root) / (2 * a));
        }

        if (low <= high)
        {
            bottom = MathF.Min(bottom, low);
            top = MathF.Max(top, high);
        }
    }
}
