using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// A named local frame on a component where the next component attaches, optionally through a joint.
/// A child's world transform is <c>joint rotation × mount frame × parent world</c> (System.Numerics row vectors).
/// </summary>
/// <param name="Name">Identifier, e.g. <see cref="MountPointNames.BoomPin"/>.</param>
/// <param name="Position">Origin of the frame in the component's local frame (meters).</param>
/// <param name="Joint">The joint the attached component turns about, or null for a rigid mount.</param>
public sealed record MountPoint(string Name, Vector3 Position, JointDefinition? Joint = null)
{
    /// <summary>Orientation of the frame relative to the component (identity: axes parallel to the component's).</summary>
    public Quaternion Orientation { get; init; } = Quaternion.Identity;

    /// <summary>Mount frame → component frame.</summary>
    public Matrix4x4 LocalTransform => Matrix4x4.CreateFromQuaternion(Orientation) * Matrix4x4.CreateTranslation(Position);

    /// <summary>
    /// World transform of a component attached here, given the parent's world transform and the joint angle
    /// (ignored for a rigid mount). The angle is applied as given; clamp it with <see cref="JointDefinition.Clamp"/>.
    /// </summary>
    public Matrix4x4 Attach(in Matrix4x4 parentWorld, float angle = 0f)
    {
        var local = LocalTransform * parentWorld;
        return Joint is null ? local : Joint.Rotation(angle) * local;
    }
}

/// <summary>Names of the mount points the built-in components declare.</summary>
public static class MountPointNames
{
    /// <summary>Undercarriage → upper structure (swing joint).</summary>
    public const string SlewingRing = "slewing-ring";

    /// <summary>Upper structure → boom (boom joint).</summary>
    public const string BoomPin = "boom-pin";

    /// <summary>Boom → stick (stick joint).</summary>
    public const string StickPin = "stick-pin";

    /// <summary>Stick → tool through the quick coupler (tool joint).</summary>
    public const string Coupler = "coupler";

    /// <summary>The tool's cutting edge (no further component attaches).</summary>
    public const string CuttingEdge = "cutting-edge";
}
