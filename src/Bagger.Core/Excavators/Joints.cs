using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>The four joints of an excavator, from the slewing ring out to the tool.</summary>
public enum JointKind
{
    /// <summary>Slewing ring: the upper structure turns on the undercarriage (yaw about +Y, unlimited).</summary>
    Swing,

    /// <summary>Boom foot pin: the boom pitches relative to the upper structure (about +Z).</summary>
    Boom,

    /// <summary>Boom–stick pin: the stick pitches relative to the boom (about +Z).</summary>
    Stick,

    /// <summary>Quick-coupler pin: the tool pitches relative to the stick (about +Z).</summary>
    Tool,
}

/// <summary>
/// A revolute joint at a mount point: its rotation axis in the mount frame, its range and its default angle
/// (radians). Positive pitch raises (+X toward +Y); positive swing turns left (counter-clockwise seen from above).
/// </summary>
/// <param name="Kind">Which joint this is.</param>
/// <param name="Axis">Unit rotation axis in the mount point's frame.</param>
/// <param name="MinAngle">Lowest angle; <see cref="float.NegativeInfinity"/> for an unlimited joint.</param>
/// <param name="MaxAngle">Highest angle; <see cref="float.PositiveInfinity"/> for an unlimited joint.</param>
/// <param name="DefaultAngle">Angle at spawn.</param>
public sealed record JointDefinition(JointKind Kind, Vector3 Axis, float MinAngle, float MaxAngle, float DefaultAngle)
{
    /// <summary>False for a joint that turns endlessly, like the slewing ring.</summary>
    public bool IsLimited => !float.IsInfinity(MinAngle) || !float.IsInfinity(MaxAngle);

    /// <summary>A joint limited to [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static JointDefinition Limited(JointKind kind, Vector3 axis, float min, float max, float defaultAngle)
    {
        if (!(min <= defaultAngle && defaultAngle <= max))
        {
            throw new ArgumentOutOfRangeException(nameof(defaultAngle), defaultAngle, $"The default angle must lie in [{min}, {max}].");
        }

        return new(kind, axis, min, max, defaultAngle);
    }

    /// <summary>A joint without limits, like the slewing ring.</summary>
    public static JointDefinition Unlimited(JointKind kind, Vector3 axis, float defaultAngle = 0f) =>
        new(kind, axis, float.NegativeInfinity, float.PositiveInfinity, defaultAngle);

    /// <summary>
    /// Keeps <paramref name="angle"/> inside the range: limited joints clamp, unlimited joints wrap into (−π, π].
    /// </summary>
    public float Clamp(float angle)
    {
        if (IsLimited)
        {
            return Math.Clamp(angle, MinAngle, MaxAngle);
        }

        var wrapped = MathF.IEEERemainder(angle, 2 * MathF.PI);
        return wrapped <= -MathF.PI ? wrapped + (2 * MathF.PI) : wrapped;
    }

    /// <summary>The joint's rotation by <paramref name="angle"/> (no clamping).</summary>
    public Matrix4x4 Rotation(float angle) => Matrix4x4.CreateFromAxisAngle(Axis, angle);
}

/// <summary>An angle (radians) for each joint.</summary>
/// <param name="Swing">Slewing ring yaw.</param>
/// <param name="Boom">Boom pitch relative to the upper structure.</param>
/// <param name="Stick">Stick pitch relative to the boom.</param>
/// <param name="Tool">Tool pitch relative to the stick.</param>
public readonly record struct JointAngles(float Swing, float Boom, float Stick, float Tool)
{
    /// <summary>The angle of joint <paramref name="kind"/>.</summary>
    public float this[JointKind kind] => kind switch
    {
        JointKind.Swing => Swing,
        JointKind.Boom => Boom,
        JointKind.Stick => Stick,
        JointKind.Tool => Tool,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>A copy with joint <paramref name="kind"/> set to <paramref name="angle"/>.</summary>
    public JointAngles With(JointKind kind, float angle) => kind switch
    {
        JointKind.Swing => this with { Swing = angle },
        JointKind.Boom => this with { Boom = angle },
        JointKind.Stick => this with { Stick = angle },
        JointKind.Tool => this with { Tool = angle },
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
