using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// Where the excavator stands: the ground point under the undercarriage's center, its heading and how it tilts on
/// uneven ground.
/// </summary>
/// <param name="Position">World position of the undercarriage origin (on the ground), in meters.</param>
/// <param name="Heading">Yaw about +Y in radians; 0 faces +X, positive turns left (counter-clockwise seen from above).</param>
public readonly record struct VehiclePose(Vector3 Position, float Heading)
{
    /// <summary>Tilt about the vehicle's sideways axis in radians; positive raises the front.</summary>
    public float Pitch { get; init; }

    /// <summary>Tilt about the vehicle's forward axis in radians; positive lowers the right side.</summary>
    public float Roll { get; init; }

    /// <summary>Undercarriage frame → world: roll, then pitch, then heading, then the position.</summary>
    public Matrix4x4 Transform =>
        Matrix4x4.CreateRotationX(Roll) * Matrix4x4.CreateRotationZ(Pitch) * Matrix4x4.CreateRotationY(Heading) * Matrix4x4.CreateTranslation(Position);
}

/// <summary>World positions of a cylinder's pins.</summary>
/// <param name="Mount">The cylinder.</param>
/// <param name="Base">World position of the base (barrel) pin.</param>
/// <param name="Rod">World position of the rod pin.</param>
public readonly record struct CylinderPose(CylinderMount Mount, Vector3 Base, Vector3 Rod)
{
    /// <summary>Current pin-to-pin length in meters.</summary>
    public float Length => Vector3.Distance(Base, Rod);
}

/// <summary>The result of <see cref="ExcavatorKinematics.Solve"/>: world transforms of every part and the tool tip.</summary>
public sealed class ExcavatorTransforms
{
    private readonly Matrix4x4[] _components;

    internal ExcavatorTransforms(Matrix4x4[] components, Vector3 toolTip, CylinderPose[] cylinders)
    {
        _components = components;
        ToolTip = toolTip;
        Cylinders = cylinders;
    }

    /// <summary>Local → world transform of the component in slot <paramref name="kind"/>.</summary>
    public Matrix4x4 this[ComponentKind kind] =>
        Enum.IsDefined(kind) ? _components[(int)kind] : throw new ArgumentOutOfRangeException(nameof(kind), kind, null);

    /// <summary>World position of the tool tip (the bucket's cutting edge).</summary>
    public Vector3 ToolTip { get; }

    /// <summary>Pin positions of every cylinder, in <see cref="ExcavatorDefinition.Cylinders"/> order.</summary>
    public IReadOnlyList<CylinderPose> Cylinders { get; }
}

/// <summary>Forward kinematics: from the vehicle pose and the joint angles to world transforms.</summary>
public static class ExcavatorKinematics
{
    /// <summary>
    /// Chains the mount points from the undercarriage out to the tool. Angles are used as given (no clamping),
    /// so analytic checks can use any angle.
    /// </summary>
    public static ExcavatorTransforms Solve(ExcavatorDefinition definition, VehiclePose pose, JointAngles angles)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var frames = new Matrix4x4[5];
        frames[(int)ComponentKind.Undercarriage] = pose.Transform;
        frames[(int)ComponentKind.UpperStructure] = definition.Undercarriage.SlewingRing.Attach(frames[(int)ComponentKind.Undercarriage], angles.Swing);
        frames[(int)ComponentKind.Boom] = definition.UpperStructure.BoomMount.Attach(frames[(int)ComponentKind.UpperStructure], angles.Boom);
        frames[(int)ComponentKind.Stick] = definition.Boom.StickMount.Attach(frames[(int)ComponentKind.Boom], angles.Stick);
        frames[(int)ComponentKind.Tool] = definition.Stick.CouplerMount.Attach(frames[(int)ComponentKind.Stick], angles.Tool);

        var toolTip = Vector3.Transform(definition.Tool.TipPosition, frames[(int)ComponentKind.Tool]);
        var cylinders = new CylinderPose[definition.Cylinders.Count];
        for (var i = 0; i < cylinders.Length; i++)
        {
            var mount = definition.Cylinders[i];
            cylinders[i] = new(
                mount,
                Vector3.Transform(mount.BaseAnchor, frames[(int)mount.BaseFrame]),
                Vector3.Transform(mount.RodAnchor, frames[(int)mount.RodFrame]));
        }

        return new(frames, toolTip, cylinders);
    }
}
