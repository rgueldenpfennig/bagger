using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// A spawned excavator: its <see cref="ExcavatorDefinition"/>, where it stands and its joint angles. Joint
/// angles are always kept inside their limits. World transforms are recomputed only when something changes.
/// </summary>
public sealed class Excavator
{
    private ExcavatorTransforms? _transforms;
    private VehiclePose _pose;
    private JointAngles _joints;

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

    /// <summary>World transforms of every part, for the current pose and joint angles.</summary>
    public ExcavatorTransforms Transforms => _transforms ??= ExcavatorKinematics.Solve(Definition, _pose, _joints);

    /// <summary>World position of the tool tip.</summary>
    public Vector3 ToolTip => Transforms.ToolTip;

    /// <summary>Sets one joint, clamped to its range.</summary>
    public void SetJoint(JointKind kind, float angle) => Joints = _joints.With(kind, angle);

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
}
