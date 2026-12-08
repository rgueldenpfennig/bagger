using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>Skid-steering tuning of a <see cref="TrackedUndercarriage"/>: it can spin on the spot.</summary>
/// <param name="MaxSpeed">Top speed (forward and backward) in m/s.</param>
/// <param name="Acceleration">How quickly it speeds up, in m/s².</param>
/// <param name="Braking">How quickly it slows down when the input eases off or reverses, in m/s².</param>
/// <param name="MaxTurnRate">Turn rate at full input in rad/s, with or without driving.</param>
/// <param name="TurnAcceleration">How quickly the turn rate changes, in rad/s².</param>
public sealed record TrackDrive(float MaxSpeed, float Acceleration, float Braking, float MaxTurnRate, float TurnAcceleration);

/// <summary>
/// Car-like tuning of a <see cref="WheeledUndercarriage"/>: the front axle steers, so the turning radius follows
/// from the wheelbase and the steering angle, and the machine cannot turn while it stands still.
/// </summary>
/// <param name="MaxSpeed">Top speed (forward and backward) in m/s.</param>
/// <param name="Acceleration">How quickly it speeds up, in m/s².</param>
/// <param name="Braking">How quickly it slows down when the input eases off or reverses, in m/s².</param>
/// <param name="MaxSteeringAngle">Steering angle at full input in radians.</param>
/// <param name="SteeringRate">How quickly the steering angle changes, in rad/s.</param>
public sealed record WheelDrive(float MaxSpeed, float Acceleration, float Braking, float MaxSteeringAngle, float SteeringRate);

/// <summary>How the undercarriage is moving.</summary>
/// <param name="Speed">Signed speed along the heading in m/s (positive forward).</param>
/// <param name="YawRate">Turn rate in rad/s (positive turns left).</param>
/// <param name="SteeringAngle">Front-wheel steering angle in radians (positive steers left; always 0 on tracks).</param>
public readonly record struct DriveState(float Speed, float YawRate, float SteeringAngle);

/// <summary>
/// The arcade kinematic model: controlled speeds and accelerations, joints within their limits, and no mass,
/// tipping or collisions. Pure functions of their inputs, so a replayed input sequence reproduces every pose
/// bit for bit.
/// </summary>
public static class ExcavatorMotion
{
    /// <summary>Moves <paramref name="value"/> toward <paramref name="target"/> by at most <paramref name="maxDelta"/>.</summary>
    public static float Approach(float value, float target, float maxDelta) =>
        value < target ? MathF.Min(value + maxDelta, target) : MathF.Max(value - maxDelta, target);

    /// <summary>
    /// Advances one joint by <paramref name="dt"/> seconds. The target speed is <paramref name="axis"/> (clamped to
    /// [−1, 1]) times the joint's top speed; the speed eases toward it, and a limited joint eases out early enough
    /// to come to rest exactly at its limit.
    /// </summary>
    /// <returns>The new angle (inside the joint's range) and angular speed.</returns>
    public static (float Angle, float Speed) StepJoint(JointDefinition joint, float angle, float speed, float axis, float dt)
    {
        ArgumentNullException.ThrowIfNull(joint);
        var motion = joint.Motion;
        var target = Math.Clamp(axis, -1f, 1f) * motion.MaxSpeed;
        if (joint.IsLimited)
        {
            // Never faster than what can still stop in the room left before the limit (v² = 2·a·d).
            var up = MathF.Sqrt(2 * motion.Acceleration * MathF.Max(0, joint.MaxAngle - angle));
            var down = MathF.Sqrt(2 * motion.Acceleration * MathF.Max(0, angle - joint.MinAngle));
            target = Math.Clamp(target, -down, up);
        }

        speed = Approach(speed, target, motion.Acceleration * dt);
        var next = angle + (speed * dt);
        var clamped = joint.Clamp(next);
        if (joint.IsLimited && clamped != next)
        {
            speed = 0;
        }

        return (clamped, speed);
    }

    /// <summary>
    /// Updates the drive of <paramref name="undercarriage"/> for one step from the drive and turn axes (each
    /// clamped to [−1, 1]): speeds and turn rate ease toward their targets instead of jumping.
    /// </summary>
    public static DriveState StepDrive(Undercarriage undercarriage, DriveState state, float drive, float turn, float dt)
    {
        ArgumentNullException.ThrowIfNull(undercarriage);
        drive = Math.Clamp(drive, -1f, 1f);
        turn = Math.Clamp(turn, -1f, 1f);
        return undercarriage switch
        {
            TrackedUndercarriage tracked => StepTracked(tracked.Drive, state, drive, turn, dt),
            WheeledUndercarriage wheeled => StepWheeled(wheeled, state, drive, turn, dt),
            _ => throw new ArgumentException($"Unknown undercarriage type {undercarriage.GetType().Name}.", nameof(undercarriage)),
        };
    }

    /// <summary>
    /// Moves <paramref name="pose"/> along the arc given by the drive's speed and yaw rate for <paramref name="dt"/>
    /// seconds. Following the chord of the arc keeps constant-speed circles exactly round. The height and tilt stay as
    /// they are (see <see cref="VehicleGrounding"/>).
    /// </summary>
    public static VehiclePose Advance(VehiclePose pose, DriveState drive, float dt)
    {
        var turn = drive.YawRate * dt;
        var half = turn / 2;
        var chord = drive.Speed * dt * (half == 0 ? 1f : MathF.Sin(half) / half);
        var direction = Forward(pose.Heading + half);
        return pose with { Position = pose.Position + (direction * chord), Heading = JointDefinition.Wrap(pose.Heading + turn) };
    }

    /// <summary>The ground direction a vehicle with <paramref name="heading"/> faces (0 → +X, positive turns left).</summary>
    public static Vector3 Forward(float heading) => new(MathF.Cos(heading), 0, -MathF.Sin(heading));

    private static DriveState StepTracked(TrackDrive tuning, DriveState state, float drive, float turn, float dt)
    {
        var speed = StepSpeed(state.Speed, drive * tuning.MaxSpeed, tuning.Acceleration, tuning.Braking, dt);
        var yawRate = Approach(state.YawRate, turn * tuning.MaxTurnRate, tuning.TurnAcceleration * dt);
        return new(speed, yawRate, 0);
    }

    // Front-axle steering: the path's curvature is tan(steering) / wheelbase, so a standing machine cannot turn.
    private static DriveState StepWheeled(WheeledUndercarriage wheeled, DriveState state, float drive, float turn, float dt)
    {
        var tuning = wheeled.Drive;
        var speed = StepSpeed(state.Speed, drive * tuning.MaxSpeed, tuning.Acceleration, tuning.Braking, dt);
        var steering = Approach(state.SteeringAngle, turn * tuning.MaxSteeringAngle, tuning.SteeringRate * dt);
        return new(speed, speed * MathF.Tan(steering) / wheeled.Wheelbase, steering);
    }

    // Speeding up in the current direction uses the acceleration; slowing down or reversing brakes, and a
    // reversal stops at zero for one step instead of jumping through it.
    private static float StepSpeed(float speed, float target, float acceleration, float braking, float dt)
    {
        var speedingUp = speed == 0 || (MathF.Sign(target) == MathF.Sign(speed) && MathF.Abs(target) > MathF.Abs(speed));
        if (speedingUp)
        {
            return Approach(speed, target, acceleration * dt);
        }

        var next = Approach(speed, target, braking * dt);
        return MathF.Sign(next) == -MathF.Sign(speed) ? 0 : next;
    }
}
