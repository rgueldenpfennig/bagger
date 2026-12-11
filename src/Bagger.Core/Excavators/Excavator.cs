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
    private ToolDigging? _digging;

    // The dig speed scale of boom, stick and tool (in ArmJoints order), eased toward their targets (see Update).
    private readonly float[] _digScales = [1, 1, 1];

    /// <summary>Spawns <paramref name="definition"/> at <paramref name="pose"/> with every joint at its default angle.</summary>
    public Excavator(ExcavatorDefinition definition, VehiclePose pose)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        _digging = definition.Tool.Digging;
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

    /// <summary>True when the tool cut soil in the last <see cref="Dig"/>; the machine then cannot drive.</summary>
    public bool IsCutting => Load.IsCutting;

    /// <summary>
    /// The force in N with which the soil resists the tool's cut, as of the last <see cref="Dig"/> (see
    /// <see cref="DigForce.Cutting"/>): while its cutting edge is below the surface, full or not (a full tool slices on
    /// through the soil, see <see cref="ToolLoad.WouldSlice"/>); 0 otherwise.
    /// </summary>
    public float CuttingForce
    {
        get
        {
            if (_digging is not { } digging || Load.DepthOfCut <= 0)
            {
                return 0;
            }

            return DigForce.Cutting(digging.CuttingWidth, Load.DepthOfCut, Load.CuttingSpeed);
        }
    }

    /// <summary>
    /// The share of its commanded speed that the soil leaves the slowest of boom, stick and tool (see
    /// <see cref="SpeedScale"/>): 1 while nothing slows them.
    /// </summary>
    public float DigResistance => MathF.Min(_digScales[0], MathF.Min(_digScales[1], _digScales[2]));

    /// <summary>
    /// How deep the tool is in the soil in meters (see <see cref="ToolContact.Depth"/>), as of the last
    /// <see cref="Update"/> with ground or <see cref="Dig"/>; 0 above the soil and for a tool that does not dig.
    /// </summary>
    public float ToolDepth { get; private set; }

    /// <summary>
    /// The share of its commanded speed that joint <paramref name="kind"/> keeps against the soil, between 0 (stalled)
    /// and 1; always 1 for the swing (see <see cref="Update"/>).
    /// </summary>
    public float SpeedScale(JointKind kind) => kind == JointKind.Swing ? 1 : _digScales[(int)kind - 1];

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
    /// <para>
    /// The soil resists a cut: each of boom, stick and tool whose commanded motion drives the cutting edge into the
    /// soil, the way the opening faces (not back first), while the edge is below the surface (a
    /// <see cref="CuttingForce"/>, full or not), aims for <see cref="DigForce.SpeedScale"/> of its speed against its
    /// <see cref="JointMotion.MaxForce"/>; every other joint aims for its full speed, and the swing is never slowed. The
    /// scale eases toward that target (<see cref="DigTuning.ResistanceTimeConstant"/>, at most
    /// <see cref="DigTuning.MaxResistanceStep"/> per step), so the arm never jerks. While the tool cuts or is deeper
    /// than <see cref="DigTuning.MaxPushDepth"/>, the machine stands still at once and the drive and turn inputs are
    /// ignored.
    /// </para>
    /// <para>
    /// The soil pushes back on a tool that would not slice through it in this step (see
    /// <see cref="ToolLoad.WouldSlice"/>: back first or too slow; no soil inside its cutting shape counts as no slice):
    /// boom, stick and tool are checked in that order, and a step that would take the tool deeper than
    /// <see cref="DigTuning.MaxPushDepth"/>, and deeper than it already is, stops short where it reaches that depth and
    /// the joint stops. A full tool that leads with its edge is not blocked, so a stroke can be finished: it slices on
    /// through the soil against the same resistance, without taking more soil in. The swing is never blocked.
    /// </para>
    /// </remarks>
    public void Update(in ControlInput input, float dt, PlayArea area, ISoilVolume? ground = null)
    {
        Resist(input, dt);
        var joints = _joints;
        var speeds = _jointSpeeds;
        foreach (var kind in JointKinds)
        {
            var axis = input[kind] * SpeedScale(kind);
            var (angle, speed) = ExcavatorMotion.StepJoint(Definition.GetJoint(kind), joints[kind], speeds[kind], axis, dt);
            joints = joints.With(kind, angle);
            speeds = speeds.With(kind, speed);
        }

        var drive = IsCutting || ToolDepth > DigTuning.MaxPushDepth
            ? Drive with { Speed = 0, YawRate = 0 }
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

        if (ground is not null && _digging is not null)
        {
            ToolDepth = Push(ground, _digging, pose, ref joints, ref speeds, dt);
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
        var toolTransform = Transforms[ComponentKind.Tool];
        Load.Step(soil, Definition.Tool, toolTransform, velocity, dt);
        ToolDepth = _digging is null ? 0 : ToolContact.Depth(soil, _digging.Outline, toolTransform);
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
        _digging = tool.Digging;
        Joints = _joints;
    }

    // Moves the arm from the current angles toward `target` (the joints' free step, at `pose`) one joint at a time, and
    // cuts short every boom, stick or tool step that pushes the tool too deep without slicing (see Update). Returns the tool's depth at
    // the resulting angles.
    private float Push(ISoilVolume ground, ToolDigging digging, VehiclePose pose, ref JointAngles target, ref JointAngles speeds, float dt)
    {
        var arm = new ArmChain(Definition, pose, target.Swing);
        var toolTarget = arm.Tool(target);
        var velocity = (Vector3.Transform(Definition.Tool.TipPosition, toolTarget) - ToolTip) / dt;
        if (Load.WouldSlice(Definition.Tool, toolTarget, velocity)
            && DigForce.DepthOfCut(ground, Definition.Tool, digging, toolTarget) > 0
            && ground.VolumeInside(digging.CuttingShape.Transform(toolTarget)) > 0)
        {
            return ToolContact.Depth(ground, digging.Outline, toolTarget);
        }

        var angles = new JointAngles(target.Swing, _joints.Boom, _joints.Stick, _joints.Tool);
        var depth = ToolContact.Depth(ground, digging.Outline, arm.Tool(angles));
        foreach (var kind in ArmJoints)
        {
            var from = angles[kind];
            var to = target[kind];
            if (from == to)
            {
                continue;
            }

            var limit = MathF.Max(DigTuning.MaxPushDepth, depth);
            var next = ToolContact.Depth(ground, digging.Outline, arm.Tool(angles.With(kind, to)));
            if (next > limit)
            {
                // Bisect for the farthest share of the step that stays within the limit: the start always does.
                var allowed = 0f;
                var high = 1f;
                next = depth;
                for (var k = 0; k < PushBisections; k++)
                {
                    var middle = (allowed + high) / 2;
                    var trial = ToolContact.Depth(ground, digging.Outline, arm.Tool(angles.With(kind, from + ((to - from) * middle))));
                    if (trial <= limit)
                    {
                        allowed = middle;
                        next = trial;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                to = from + ((to - from) * allowed);
                speeds = speeds.With(kind, 0);
            }

            angles = angles.With(kind, to);
            depth = next;
        }

        target = angles;
        return depth;
    }

    // Eases the dig speed scale of boom, stick and tool toward their targets for this step (see Update). A joint pushes
    // the cut when its commanded motion moves the cutting edge the way the opening faces, so soil enters it; pulling the
    // tool out back first is never slowed. The edge's motion per joint is a finite difference of the forward kinematics at the
    // current pose.
    private void Resist(in ControlInput input, float dt)
    {
        var force = CuttingForce;
        Vector3 tip = default;
        Vector3 opening = default;
        ArmChain arm = default;
        if (force > 0)
        {
            var tool = Transforms[ComponentKind.Tool];
            tip = Vector3.Transform(Definition.Tool.TipPosition, tool);
            opening = Vector3.TransformNormal(_digging!.OpeningNormal, tool);
            arm = new ArmChain(Definition, _pose, _joints.Swing);
        }

        for (var k = 0; k < ArmJoints.Length; k++)
        {
            var kind = ArmJoints[k];
            var target = 1f;
            if (force > 0 && input[kind] != 0)
            {
                var moved = Vector3.Transform(Definition.Tool.TipPosition, arm.Tool(_joints.With(kind, _joints[kind] + (MathF.Sign(input[kind]) * ProbeAngle))));
                if (Vector3.Dot(moved - tip, opening) > 0)
                {
                    target = DigForce.SpeedScale(force, Definition.GetJoint(kind).Motion.MaxForce);
                }
            }

            _digScales[k] = DigForce.Ease(_digScales[k], target, dt);
        }
    }

    // The joint angle (rad) by which Resist probes where a joint would move the cutting edge.
    private const float ProbeAngle = 1e-3f;

    // How often a blocked joint step is halved: the step stops within 1/256 of its length of the limit.
    private const int PushBisections = 8;

    private static readonly JointKind[] JointKinds = [JointKind.Swing, JointKind.Boom, JointKind.Stick, JointKind.Tool];

    private static readonly JointKind[] ArmJoints = [JointKind.Boom, JointKind.Stick, JointKind.Tool];

    // The arm from the upper structure out to the tool for one pose and swing angle, so trying boom, stick and tool
    // angles builds only the last three frames (and the same ones ExcavatorKinematics.Solve builds).
    private readonly struct ArmChain
    {
        private readonly Matrix4x4 _upper;
        private readonly MountPoint _boom;
        private readonly MountPoint _stick;
        private readonly MountPoint _coupler;

        public ArmChain(ExcavatorDefinition definition, VehiclePose pose, float swing)
        {
            _upper = definition.Undercarriage.SlewingRing.Attach(pose.Transform, swing);
            _boom = definition.UpperStructure.BoomMount;
            _stick = definition.Boom.StickMount;
            _coupler = definition.Stick.CouplerMount;
        }

        public Matrix4x4 Tool(in JointAngles angles) =>
            _coupler.Attach(_stick.Attach(_boom.Attach(_upper, angles.Boom), angles.Stick), angles.Tool);
    }
}
