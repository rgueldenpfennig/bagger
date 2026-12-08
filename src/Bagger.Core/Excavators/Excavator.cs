using System.Numerics;
using Bagger.Core.Input;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// A spawned excavator: its <see cref="ExcavatorDefinition"/>, where it stands, its joint angles and how it is
/// moving. Joint angles are always kept inside their limits. <see cref="Update"/> drives it with the arcade
/// kinematic model (<see cref="ExcavatorMotion"/>); <see cref="Dig"/> lets its tool cut, carry and dump soil. World
/// transforms are recomputed only when something changes.
/// </summary>
public sealed class Excavator
{
    private ExcavatorTransforms? _transforms;
    private VehiclePose _pose;
    private JointAngles _joints;
    private JointAngles _jointSpeeds;
    private Vector3? _lastTip;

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
            _lastTip = null;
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
            _lastTip = null;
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

    /// <summary>The soil in the tool.</summary>
    public ToolLoad Load { get; } = new();

    /// <summary>Soil in the tool in m³, between 0 and the tool's <see cref="ITool.Capacity"/>.</summary>
    public double FillVolume => Load.FillVolume;

    /// <summary>True while the tool holds soil; the tool cannot be changed then.</summary>
    public bool IsHoldingSoil => Load.IsHoldingSoil;

    /// <summary>True when the tool cut soil in the last <see cref="Dig"/>; the arm then moves slower and the machine cannot drive.</summary>
    public bool IsCutting => Load.IsCutting;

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
    /// <remarks>
    /// While the tool <see cref="IsCutting"/>, the soil resists: boom, stick and tool move at
    /// <see cref="DigTuning.Resistance"/> of their speed and the drive and turn inputs are ignored.
    /// </remarks>
    public void Update(in ControlInput input, float dt, PlayArea area, ISoilVolume? ground = null)
    {
        var joints = _joints;
        var speeds = _jointSpeeds;
        foreach (var kind in JointKinds)
        {
            var axis = IsCutting && kind != JointKind.Swing ? input[kind] * DigTuning.Resistance : input[kind];
            var (angle, speed) = ExcavatorMotion.StepJoint(Definition.GetJoint(kind), joints[kind], speeds[kind], axis, dt);
            joints = joints.With(kind, angle);
            speeds = speeds.With(kind, speed);
        }

        var drive = IsCutting
            ? ExcavatorMotion.StepDrive(Definition.Undercarriage, Drive, 0, 0, dt)
            : ExcavatorMotion.StepDrive(Definition.Undercarriage, Drive, input.Drive, input.Turn, dt);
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
    /// Lets the tool work <paramref name="soil"/> for one step of <paramref name="dt"/> seconds, after
    /// <see cref="Update"/> moved it: it cuts while its tip moves into the soil and pours soil out while tilted (see
    /// <see cref="ToolLoad.Step"/>). The tip's velocity is measured since the last call; after the excavator was
    /// placed or its tool changed, it counts as standing still.
    /// </summary>
    public void Dig(ISoilVolume soil, float dt)
    {
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dt);
        var tip = ToolTip;
        var velocity = _lastTip is { } last ? (tip - last) / dt : Vector3.Zero;
        _lastTip = tip;
        Load.Step(soil, Definition.Tool, Transforms[ComponentKind.Tool], velocity, dt);
    }

    /// <summary>
    /// Swaps the tool on the quick coupler without a respawn; pose and joint angles stay.
    /// </summary>
    /// <exception cref="ArgumentException">The tool does not fit the stick's quick coupler.</exception>
    /// <exception cref="InvalidOperationException">The current tool holds soil.</exception>
    public void ChangeTool(ITool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (IsHoldingSoil)
        {
            throw new InvalidOperationException("The tool cannot be changed while it holds soil.");
        }

        Definition = Definition.WithTool(tool);
        Joints = _joints;
    }

    private static readonly JointKind[] JointKinds = [JointKind.Swing, JointKind.Boom, JointKind.Stick, JointKind.Tool];
}
