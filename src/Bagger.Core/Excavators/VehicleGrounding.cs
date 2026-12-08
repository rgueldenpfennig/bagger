using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// Sets a vehicle on uneven ground: the soil surface is sampled under the four corners of the undercarriage's
/// footprint, and the plane through them gives its height, pitch and roll. While driving, the pose eases toward that
/// plane, which smooths out the steps of a dug surface.
/// </summary>
public static class VehicleGrounding
{
    /// <summary>Time constant of the easing in seconds: a change of the ground is about 63 % followed in this time.</summary>
    public const float SettleTime = 0.1f;

    /// <summary>
    /// <paramref name="pose"/> resting on <paramref name="ground"/>: same X, Z and heading; height and tilt from the
    /// plane that best fits the surface under the corners of <paramref name="footprint"/> (a box in the vehicle frame;
    /// only X and Z matter).
    /// </summary>
    public static VehiclePose Fit(VehiclePose pose, BoundingBox footprint, ISoilVolume ground)
    {
        ArgumentNullException.ThrowIfNull(ground);
        var cos = MathF.Cos(pose.Heading);
        var sin = MathF.Sin(pose.Heading);
        var position = pose.Position;

        // Rotation about +Y by the heading (see VehiclePose.Transform); X is forward, Z is right.
        float Sample(float x, float z) => ground.SurfaceHeight(position.X + (x * cos) + (z * sin), position.Z + (z * cos) - (x * sin));

        var (rear, front, left, right) = (footprint.Min.X, footprint.Max.X, footprint.Min.Z, footprint.Max.Z);
        var rearLeft = Sample(rear, left);
        var rearRight = Sample(rear, right);
        var frontLeft = Sample(front, left);
        var frontRight = Sample(front, right);

        // On a rectangle, the least-squares plane through the corners has these slopes and passes through their mean.
        var slopeForward = (frontLeft + frontRight - rearLeft - rearRight) / (2 * (front - rear));
        var slopeLeft = (rearLeft + frontLeft - rearRight - frontRight) / (2 * (right - left));
        var mean = (rearLeft + rearRight + frontLeft + frontRight) / 4;
        var height = mean - (slopeForward * (rear + front) / 2) + (slopeLeft * (left + right) / 2);
        return pose with
        {
            Position = new Vector3(position.X, height, position.Z),
            Pitch = MathF.Atan(slopeForward),
            Roll = MathF.Atan(slopeLeft),
        };
    }

    /// <summary>
    /// Eases the height and tilt of <paramref name="pose"/> toward <see cref="Fit"/> over <paramref name="dt"/>
    /// seconds; X, Z and heading are kept.
    /// </summary>
    public static VehiclePose Follow(VehiclePose pose, BoundingBox footprint, ISoilVolume ground, float dt)
    {
        var target = Fit(pose, footprint, ground);
        var follow = 1 - MathF.Exp(-dt / SettleTime);
        var position = pose.Position;
        return pose with
        {
            Position = new Vector3(position.X, Lerp(position.Y, target.Position.Y, follow), position.Z),
            Pitch = Lerp(pose.Pitch, target.Pitch, follow),
            Roll = Lerp(pose.Roll, target.Roll, follow),
        };
    }

    private static float Lerp(float from, float to, float amount) => from + ((to - from) * amount);
}
