using System.Diagnostics.CodeAnalysis;

namespace Bagger.Core.Excavators;

/// <summary>A configuration choice: which undercarriage and which tool, by catalog id.</summary>
/// <param name="UndercarriageId">Id of an undercarriage in the catalog.</param>
/// <param name="ToolId">Id of a tool in the catalog.</param>
public sealed record ExcavatorSelection(string UndercarriageId, string ToolId);

/// <summary>
/// The parts a player can choose from: undercarriages and tools, each with an id and a translation key for
/// its name, in display order. Upper structure, boom and stick are fixed for now. Menus are built from it,
/// so no part list is hard-coded anywhere else.
/// </summary>
public sealed class PartsCatalog
{
    /// <param name="undercarriages">Choosable undercarriages; at least one, ids unique.</param>
    /// <param name="tools">Choosable tools; at least one, ids unique.</param>
    /// <param name="upperStructure">The house every configuration uses.</param>
    /// <param name="boom">The boom every configuration uses.</param>
    /// <param name="stick">The stick every configuration uses.</param>
    public PartsCatalog(IReadOnlyList<Undercarriage> undercarriages, IReadOnlyList<ITool> tools, UpperStructure upperStructure, Boom boom, Stick stick)
    {
        Undercarriages = RequireUniqueIds(undercarriages, nameof(undercarriages));
        Tools = RequireUniqueIds(tools, nameof(tools));
        ArgumentNullException.ThrowIfNull(upperStructure);
        ArgumentNullException.ThrowIfNull(boom);
        ArgumentNullException.ThrowIfNull(stick);
        UpperStructure = upperStructure;
        Boom = boom;
        Stick = stick;
    }

    /// <summary>The built-in parts: tracked and wheeled; bucket and ditch bucket.</summary>
    public static PartsCatalog Default { get; } = new(
        [BuiltInParts.Tracked, BuiltInParts.Wheeled],
        [BuiltInParts.Bucket, BuiltInParts.DitchBucket],
        BuiltInParts.House,
        BuiltInParts.Boom,
        BuiltInParts.Stick);

    /// <summary>Choosable undercarriages in display order.</summary>
    public IReadOnlyList<Undercarriage> Undercarriages { get; }

    /// <summary>Choosable tools in display order.</summary>
    public IReadOnlyList<ITool> Tools { get; }

    /// <summary>The house every configuration uses.</summary>
    public UpperStructure UpperStructure { get; }

    /// <summary>The boom every configuration uses.</summary>
    public Boom Boom { get; }

    /// <summary>The stick every configuration uses.</summary>
    public Stick Stick { get; }

    /// <summary>The first undercarriage and the first tool.</summary>
    public ExcavatorSelection DefaultSelection => new(Undercarriages[0].Id, Tools[0].Id);

    /// <summary>The undercarriage with <paramref name="id"/>, or null.</summary>
    public Undercarriage? FindUndercarriage(string id) => Find(Undercarriages, id);

    /// <summary>The tool with <paramref name="id"/>, or null.</summary>
    public ITool? FindTool(string id) => Find(Tools, id);

    /// <summary>
    /// Builds and validates the excavator for <paramref name="selection"/>. Unknown ids and invalid combinations
    /// return false with the reasons.
    /// </summary>
    public bool TryBuild(ExcavatorSelection selection, [NotNullWhen(true)] out ExcavatorDefinition? definition, out IReadOnlyList<DefinitionError> errors)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var undercarriage = FindUndercarriage(selection.UndercarriageId);
        var tool = FindTool(selection.ToolId);
        if (undercarriage is null || tool is null)
        {
            var unknown = new List<DefinitionError>();
            if (undercarriage is null)
            {
                unknown.Add(Unknown(ComponentKind.Undercarriage, selection.UndercarriageId));
            }

            if (tool is null)
            {
                unknown.Add(Unknown(ComponentKind.Tool, selection.ToolId));
            }

            definition = null;
            errors = unknown;
            return false;
        }

        return ExcavatorDefinition.TryCreate(undercarriage, UpperStructure, Boom, Stick, tool, out definition, out errors);
    }

    /// <summary>Builds the excavator for <paramref name="selection"/>.</summary>
    /// <exception cref="ArgumentException">A part is unknown or the combination is invalid.</exception>
    public ExcavatorDefinition Build(ExcavatorSelection selection) =>
        TryBuild(selection, out var definition, out var errors)
            ? definition
            : throw new ArgumentException($"Invalid selection: {string.Join(" ", errors.Select(error => error.Message))}", nameof(selection));

    private static DefinitionError Unknown(ComponentKind kind, string id) =>
        new(DefinitionProblem.UnknownPart, kind, id, null, $"The catalog has no {kind} '{id}'.");

    private static T? Find<T>(IReadOnlyList<T> parts, string id)
        where T : class, IExcavatorComponent
    {
        foreach (var part in parts)
        {
            if (part.Id == id)
            {
                return part;
            }
        }

        return null;
    }

    private static IReadOnlyList<T> RequireUniqueIds<T>(IReadOnlyList<T> parts, string paramName)
        where T : IExcavatorComponent
    {
        ArgumentNullException.ThrowIfNull(parts, paramName);
        if (parts.Count == 0)
        {
            throw new ArgumentException("The catalog needs at least one part of each choosable kind.", paramName);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in parts)
        {
            if (part is null || !ids.Add(part.Id))
            {
                throw new ArgumentException($"Parts must be non-null with unique ids ('{part?.Id}').", paramName);
            }
        }

        return [.. parts];
    }
}
