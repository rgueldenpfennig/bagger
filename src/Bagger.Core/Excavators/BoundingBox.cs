using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>An axis-aligned box in a component's local frame (meters), e.g. its declared dimensions.</summary>
/// <param name="Min">Corner with the smallest coordinates.</param>
/// <param name="Max">Corner with the largest coordinates.</param>
public readonly record struct BoundingBox(Vector3 Min, Vector3 Max)
{
    /// <summary>Edge lengths along X (length), Y (height) and Z (width).</summary>
    public Vector3 Size => Max - Min;

    /// <summary>True if <paramref name="point"/> lies inside the box, allowing <paramref name="tolerance"/> on every side.</summary>
    public bool Contains(Vector3 point, float tolerance = 0f) =>
        point.X >= Min.X - tolerance && point.X <= Max.X + tolerance
        && point.Y >= Min.Y - tolerance && point.Y <= Max.Y + tolerance
        && point.Z >= Min.Z - tolerance && point.Z <= Max.Z + tolerance;

    /// <summary>The smallest box containing this box and <paramref name="other"/>.</summary>
    public BoundingBox Union(BoundingBox other) => new(Vector3.Min(Min, other.Min), Vector3.Max(Max, other.Max));

    /// <summary>
    /// The axis-aligned box around this box after <paramref name="transform"/> (an affine matrix, e.g. a model
    /// matrix): it contains all eight transformed corners.
    /// </summary>
    public BoundingBox Transform(in Matrix4x4 transform)
    {
        // Arvo's method: per output axis, the smaller and larger product of each input axis summed separately.
        var translation = transform.Translation;
        var min = translation;
        var max = translation;
        Accumulate(new Vector3(transform.M11, transform.M12, transform.M13), Min.X, Max.X, ref min, ref max);
        Accumulate(new Vector3(transform.M21, transform.M22, transform.M23), Min.Y, Max.Y, ref min, ref max);
        Accumulate(new Vector3(transform.M31, transform.M32, transform.M33), Min.Z, Max.Z, ref min, ref max);
        return new BoundingBox(min, max);
    }

    private static void Accumulate(Vector3 axis, float low, float high, ref Vector3 min, ref Vector3 max)
    {
        var a = axis * low;
        var b = axis * high;
        min += Vector3.Min(a, b);
        max += Vector3.Max(a, b);
    }
}
