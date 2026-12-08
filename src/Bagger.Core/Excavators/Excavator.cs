using System.Numerics;
using Bagger.Core.Input;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// A spawned excavator: its <see cref="ExcavatorDefinition"/>, where it stands, its joint angles and how it is
/// moving. Joint angles are always kept inside their limits. <see cref="Update"/> drives it with the arcade
/// kinematic model (<see cref="ExcavatorMotion"/>). World transforms are recomputed only when something changes.
/// </summary>
public sealed class Excavator
{
    private ExcavatorTransforms? _transforms;
    private VehiclePose _pose;
    private JointAngles _joints;
    private JointAngles _jointSpeeds;

    /// <summary>Spawns <paramref name="definition"/> at <paramref name="pose"/> with every joint at its default angle.</summary>
    public Excavator(ExcavatorDefinition definition, VehiclePose pose)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        _pose = pose;
        _joints = definition.DefaultJointAngles;
    }

    /// <summary>The current assembly.</summary>
    public ExcavatorDefinition Definition { get; private set; }

    /// <summary>Where the excavator stands.</summary>
    public VehiclePose Pose
    {
        get => _pose;
        set
        {
            _pose = value;
            _transforms = null;
        }
    }

    /// <summary>Current joint angles; setting clamps each to its joint's range (the swing wraps).</summary>
    public JointAngles Joints
    {
        get => _joints;
        set
        {
            _joints = Definition.Clamp(value);
            _transforms = null;
        }
    }

    /// <summary>How the undercarriage is moving.</summary>
    public DriveState Drive { get; private set; }

    /// <summary>Angular speed of every joint in rad/s.</summary>
    public JointAngles JointSpeeds => _jointSpeeds;

    /// <summary>True while any joint (swing, boom, stick or tool) is still moving.</summary>
    public bool IsJointMoving => _jointSpeeds != default;

    /// <summary>World velocity of the undercarriage origin in m/s.</summary>
    public Vector3 Velocity => ExcavatorMotion.Forward(_pose.Heading) * Drive.Speed;

    /// <summary>World transforms of every part, for the current pose and joint angles.</summary>
    public ExcavatorTransforms Transforms => _transforms ??= ExcavatorKinematics.Solve(Definition, _pose, _joints);

    /// <summary>World position of the tool tip.</summary>
    public Vector3 ToolTip => Transforms.ToolTip;

    /// <summary>Sets one joint, clamped to its range.</summary>
    public void SetJoint(JointKind kind, float angle) => Joints = _joints.With(kind, angle);

    /// <summary>
    /// Puts the excavator straight onto <paramref name="ground"/> (e.g. after spawning): its height and tilt follow the
    /// surface under the undercarriage (see <see cref="VehicleGrounding.Fit"/>).
    /// </summary>
    public void SettleOn(ISoilVolume ground) => Pose = VehicleGrounding.Fit(_pose, Definition.Undercarriage.Bounds, ground);

    /// <summary>
    /// Advances the excavator by <paramref name="dt"/> seconds under <paramref name="input"/>: every joint and the
    /// drive ease toward the commanded speeds, the undercarriage stops at the edge of <paramref name="area"/>, and
    /// its height and tilt follow <paramref name="ground"/> (without ground they stay as they are).
    /// </summary>
    public void Update(in ControlInput input, float dt, PlayArea area, ISoilVolume? ground = null)
    {
        var joints = _joints;
        var speeds = _jointSpeeds;
        foreach (var kind in JointKinds)
        {
            var (angle, speed) = ExcavatorMotion.StepJoint(Definition.GetJoint(kind), joints[kind], speeds[kind], input[kind], dt);
            joints = joints.With(kind, angle);
            speeds = speeds.With(kind, speed);
        }

        var drive = ExcavatorMotion.StepDrive(Definition.Undercarriage, Drive, input.Drive, input.Turn, dt);
        var pose = area.Confine(ExcavatorMotion.Advance(_pose, drive, dt), Definition.Undercarriage.Bounds, out var blocked);
        if (ground is not null)
        {
            pose = VehicleGrounding.Follow(pose, Definition.Undercarriage.Bounds, ground, dt);
        }

        if (blocked)
        {
            // Tracks may keep spinning on the spot; wheels cannot turn without rolling.
            drive = drive with { Speed = 0, YawRate = Definition.Undercarriage is WheeledUndercarriage ? 0 : drive.YawRate };
        }

        Drive = drive;
        _jointSpeeds = speeds;
        if (pose != _pose || joints != _joints)
        {
            _pose = pose;
            _joints = joints;
            _transforms = null;
        }
    }

    /// <summary>
    /// Swaps the tool on the quick coupler without a respawn; pose and joint angles stay.
    /// </summary>
    /// <exception cref="ArgumentException">The tool does not fit the stick's quick coupler.</exception>
    public void ChangeTool(ITool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        Definition = Definition.WithTool(tool);
        Joints = _joints;
    }

    private static readonly JointKind[] JointKinds = [JointKind.Swing, JointKind.Boom, JointKind.Stick, JointKind.Tool];
}
