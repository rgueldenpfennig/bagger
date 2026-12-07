using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>Why an excavator assembly is invalid.</summary>
public enum DefinitionProblem
{
    /// <summary>A slot has no component (see <see cref="DefinitionError.Component"/>).</summary>
    MissingComponent,

    /// <summary>The tool's coupler class does not match the stick's quick coupler.</summary>
    CouplerMismatch,

    /// <summary>A selection names a part the catalog does not have (see <see cref="DefinitionError.PartId"/>).</summary>
    UnknownPart,
}

/// <summary>One reason an assembly was rejected.</summary>
/// <param name="Problem">What is wrong.</param>
/// <param name="Component">The slot concerned.</param>
/// <param name="PartId">Id of the part concerned, if any.</param>
/// <param name="PartNameKey">Translation key of that part's name, if known.</param>
/// <param name="Message">English description for developers (exceptions, logs); players see a translated text.</param>
public sealed record DefinitionError(DefinitionProblem Problem, ComponentKind Component, string? PartId, string? PartNameKey, string Message);

/// <summary>
/// A hydraulic cylinder of an assembly: its base and rod pins, each in the frame of the component that holds it.
/// </summary>
/// <param name="Name">Identifier, e.g. <c>"boom-left"</c>.</param>
/// <param name="Joint">The joint the cylinder drives.</param>
/// <param name="BaseFrame">Component frame of the base (barrel) pin.</param>
/// <param name="BaseAnchor">Base pin in that frame.</param>
/// <param name="RodFrame">Component frame of the rod pin (for the tool cylinder: the tool joint's frame).</param>
/// <param name="RodAnchor">Rod pin in that frame.</param>
/// <param name="Spec">Cylinder size.</param>
public sealed record CylinderMount(
    string Name,
    JointKind Joint,
    ComponentKind BaseFrame,
    Vector3 BaseAnchor,
    ComponentKind RodFrame,
    Vector3 RodAnchor,
    CylinderSpec Spec);

/// <summary>
/// An immutable, validated excavator assembly: undercarriage + upper structure + boom + stick + tool. Create it
/// with <see cref="Create"/> or <see cref="TryCreate"/>; both reject missing components and a tool whose coupler
/// class does not match the stick.
/// </summary>
public sealed class ExcavatorDefinition
{
    private readonly JointDefinition[] _joints;

    private ExcavatorDefinition(Undercarriage undercarriage, UpperStructure upperStructure, Boom boom, Stick stick, ITool tool)
    {
        Undercarriage = undercarriage;
        UpperStructure = upperStructure;
        Boom = boom;
        Stick = stick;
        Tool = tool;
        _joints = [
            undercarriage.SlewingRing.Joint!,
            upperStructure.BoomJoint,
            boom.StickJoint,
            stick.ToolJoint,
        ];
        var mirror = new Vector3(1, 1, -1);
        Cylinders = [
            new("boom-left", JointKind.Boom, ComponentKind.UpperStructure, upperStructure.BoomCylinderBase * mirror, ComponentKind.Boom, boom.BoomCylinderRodPin * mirror, boom.BoomCylinder),
            new("boom-right", JointKind.Boom, ComponentKind.UpperStructure, upperStructure.BoomCylinderBase, ComponentKind.Boom, boom.BoomCylinderRodPin, boom.BoomCylinder),
            new("stick", JointKind.Stick, ComponentKind.Boom, boom.StickCylinderBase, ComponentKind.Stick, stick.StickCylinderRodPin, boom.StickCylinder),
            new("tool", JointKind.Tool, ComponentKind.Stick, stick.ToolCylinderBase, ComponentKind.Tool, stick.ToolLinkPin, stick.ToolCylinder),
        ];
    }

    /// <summary>Tracks or wheels.</summary>
    public Undercarriage Undercarriage { get; }

    /// <summary>The house.</summary>
    public UpperStructure UpperStructure { get; }

    /// <summary>The main arm.</summary>
    public Boom Boom { get; }

    /// <summary>The second arm segment with the quick coupler.</summary>
    public Stick Stick { get; }

    /// <summary>The tool on the quick coupler.</summary>
    public ITool Tool { get; }

    /// <summary>The joints, in <see cref="JointKind"/> order (swing, boom, stick, tool).</summary>
    public IReadOnlyList<JointDefinition> Joints => _joints;

    /// <summary>The hydraulic cylinders: two for the boom, one for the stick, one for the tool.</summary>
    public IReadOnlyList<CylinderMount> Cylinders { get; }

    /// <summary>Every joint at its default angle.</summary>
    public JointAngles DefaultJointAngles => new(_joints[0].DefaultAngle, _joints[1].DefaultAngle, _joints[2].DefaultAngle, _joints[3].DefaultAngle);

    /// <summary>The component in slot <paramref name="kind"/>.</summary>
    public IExcavatorComponent this[ComponentKind kind] => kind switch
    {
        ComponentKind.Undercarriage => Undercarriage,
        ComponentKind.UpperStructure => UpperStructure,
        ComponentKind.Boom => Boom,
        ComponentKind.Stick => Stick,
        ComponentKind.Tool => Tool,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>The joint <paramref name="kind"/>.</summary>
    public JointDefinition GetJoint(JointKind kind) =>
        Enum.IsDefined(kind) ? _joints[(int)kind] : throw new ArgumentOutOfRangeException(nameof(kind), kind, null);

    /// <summary>Clamps (or, for the swing, wraps) every angle into its joint's range.</summary>
    public JointAngles Clamp(JointAngles angles) => new(
        _joints[0].Clamp(angles.Swing),
        _joints[1].Clamp(angles.Boom),
        _joints[2].Clamp(angles.Stick),
        _joints[3].Clamp(angles.Tool));

    /// <summary>Lists what is wrong with the combination; empty when it is valid.</summary>
    public static IReadOnlyList<DefinitionError> Validate(Undercarriage? undercarriage, UpperStructure? upperStructure, Boom? boom, Stick? stick, ITool? tool)
    {
        var errors = new List<DefinitionError>();
        AddIfMissing(errors, undercarriage, ComponentKind.Undercarriage);
        AddIfMissing(errors, upperStructure, ComponentKind.UpperStructure);
        AddIfMissing(errors, boom, ComponentKind.Boom);
        AddIfMissing(errors, stick, ComponentKind.Stick);
        AddIfMissing(errors, tool, ComponentKind.Tool);
        if (stick is not null && tool is not null && !string.Equals(stick.CouplerClass, tool.CouplerClass, StringComparison.Ordinal))
        {
            errors.Add(new(
                DefinitionProblem.CouplerMismatch,
                ComponentKind.Tool,
                tool.Id,
                tool.NameKey,
                $"Tool '{tool.Id}' has coupler class '{tool.CouplerClass}', but stick '{stick.Id}' has a '{stick.CouplerClass}' quick coupler."));
        }

        return errors;
    }

    /// <summary>Assembles the components, or returns false and the reasons when the combination is invalid.</summary>
    public static bool TryCreate(
        Undercarriage? undercarriage,
        UpperStructure? upperStructure,
        Boom? boom,
        Stick? stick,
        ITool? tool,
        [NotNullWhen(true)] out ExcavatorDefinition? definition,
        out IReadOnlyList<DefinitionError> errors)
    {
        errors = Validate(undercarriage, upperStructure, boom, stick, tool);
        definition = errors.Count == 0 ? new(undercarriage!, upperStructure!, boom!, stick!, tool!) : null;
        return definition is not null;
    }

    /// <summary>Assembles the components.</summary>
    /// <exception cref="ArgumentException">The combination is invalid; the message lists every reason.</exception>
    public static ExcavatorDefinition Create(Undercarriage? undercarriage, UpperStructure? upperStructure, Boom? boom, Stick? stick, ITool? tool) =>
        TryCreate(undercarriage, upperStructure, boom, stick, tool, out var definition, out var errors)
            ? definition
            : throw new ArgumentException($"Invalid excavator: {string.Join(" ", errors.Select(error => error.Message))}");

    /// <summary>The same assembly with another tool (validated like <see cref="Create"/>).</summary>
    /// <exception cref="ArgumentException">The tool does not fit the stick's quick coupler.</exception>
    public ExcavatorDefinition WithTool(ITool tool) => Create(Undercarriage, UpperStructure, Boom, Stick, tool);

    private static void AddIfMissing(List<DefinitionError> errors, IExcavatorComponent? component, ComponentKind kind)
    {
        if (component is null)
        {
            errors.Add(new(DefinitionProblem.MissingComponent, kind, null, null, $"The {kind} is missing."));
        }
    }
}
