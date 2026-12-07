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
}
