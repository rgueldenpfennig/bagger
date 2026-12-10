using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Diagnostics;

/// <summary>A point or vector in a JSON-friendly shape (System.Numerics vectors serialize no properties).</summary>
/// <param name="X">X in meters.</param>
/// <param name="Y">Y in meters.</param>
/// <param name="Z">Z in meters.</param>
public sealed record Point3(float X, float Y, float Z)
{
    /// <summary>Copies <paramref name="vector"/>.</summary>
    public static Point3 From(Vector3 vector) => new(vector.X, vector.Y, vector.Z);

    /// <summary>The point as a vector.</summary>
    public Vector3 ToVector3() => new(X, Y, Z);
}

/// <summary>The excavator as seen by browser tests (part of <see cref="EngineSnapshot"/>).</summary>
/// <param name="Undercarriage">Undercarriage id, e.g. <c>"tracked"</c>.</param>
/// <param name="Tool">Tool id, e.g. <c>"bucket"</c>.</param>
/// <param name="Position">World position of the undercarriage origin (on the ground).</param>
/// <param name="Heading">Yaw in radians.</param>
/// <param name="Joints">Joint angles in radians.</param>
/// <param name="ToolTip">World position of the tool tip.</param>
/// <param name="SpawnCount">Excavators spawned so far: 1 at start, +1 per respawn.</param>
public sealed record ExcavatorSnapshot(
    string Undercarriage,
    string Tool,
    Point3 Position,
    float Heading,
    JointAngles Joints,
    Point3 ToolTip,
    int SpawnCount)
{
    /// <summary>Signed speed along the heading in m/s (positive forward).</summary>
    public float Speed { get; init; }

    /// <summary>World velocity of the undercarriage origin in m/s.</summary>
    public Point3 Velocity { get; init; } = new(0, 0, 0);

    /// <summary>Tilt about the sideways axis in radians; positive when the front is higher.</summary>
    public float Pitch { get; init; }

    /// <summary>Tilt about the forward axis in radians; positive when the right side is lower.</summary>
    public float Roll { get; init; }
}
