using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// The square of ground the excavator may drive on, centered on the origin. Its undercarriage never leaves it.
/// </summary>
/// <param name="Size">Edge length in meters.</param>
public readonly record struct PlayArea(float Size)
{
    /// <summary>Half the edge length: the area spans [−HalfSize, HalfSize] on X and Z.</summary>
    public float HalfSize => Size / 2;

    /// <summary>
    /// Moves <paramref name="pose"/> back inside the area so its whole <paramref name="footprint"/> (a box in the
    /// vehicle frame; only X and Z matter) stays on the ground. <paramref name="blocked"/> tells whether it had to.
    /// </summary>
    public VehiclePose Confine(VehiclePose pose, BoundingBox footprint, out bool blocked)
    {
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        var cos = MathF.Cos(pose.Heading);
        var sin = MathF.Sin(pose.Heading);
        foreach (var x in (ReadOnlySpan<float>)[footprint.Min.X, footprint.Max.X])
        {
            foreach (var z in (ReadOnlySpan<float>)[footprint.Min.Z, footprint.Max.Z])
            {
                // Rotation about +Y by the heading (see VehiclePose.Transform).
                var corner = new Vector2((x * cos) + (z * sin), (z * cos) - (x * sin));
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }
        }

        var position = pose.Position;
        var x0 = Confine(position.X, min.X, max.X);
        var z0 = Confine(position.Z, min.Y, max.Y);
        blocked = x0 != position.X || z0 != position.Z;
        return blocked ? pose with { Position = new Vector3(x0, position.Y, z0) } : pose;
    }

    // Keeps [value + low, value + high] inside [−HalfSize, HalfSize] (centered if the extent does not fit).
    private float Confine(float value, float low, float high)
    {
        var lowest = -HalfSize - low;
        var highest = HalfSize - high;
        return lowest > highest ? (lowest + highest) / 2 : Math.Clamp(value, lowest, highest);
    }
}
