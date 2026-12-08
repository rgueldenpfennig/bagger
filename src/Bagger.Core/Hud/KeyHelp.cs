using Bagger.Core.Input;
using Bagger.Core.Localization;

namespace Bagger.Core.Hud;

/// <summary>A group of rows in the key help panel.</summary>
/// <param name="Id">Stable id, e.g. <c>"driving"</c> (becomes <c>data-testid="help-group-&lt;id&gt;"</c>).</param>
/// <param name="TitleKey">Translation key of the group's heading.</param>
/// <param name="Rows">The group's rows, top to bottom.</param>
public sealed record KeyHelpGroupLayout(string Id, string TitleKey, IReadOnlyList<KeyHelpRowLayout> Rows);

/// <summary>A row of the key help panel: one action, or opposing actions that share a row (forward / backward).</summary>
/// <param name="Id">Stable id, e.g. <c>"drive"</c> (becomes <c>data-testid="help-row-&lt;id&gt;"</c>).</param>
/// <param name="LabelKey">Translation key of the row's label, naming the actions in order (e.g. "Forward / backward").</param>
/// <param name="Actions">The actions whose inputs the row shows, in the order the label names them.</param>
public sealed record KeyHelpRowLayout(string Id, string LabelKey, IReadOnlyList<ControlAction> Actions);

/// <summary>The key help panel's content, ready to show: what every action is bound to on the active device.</summary>
/// <param name="Title">The panel's heading and accessible name.</param>
/// <param name="Groups">The groups, in display order.</param>
public sealed record KeyHelpModel(string Title, IReadOnlyList<KeyHelpGroupModel> Groups);

/// <summary>A translated group of the key help panel.</summary>
/// <param name="Id">Stable id (see <see cref="KeyHelpGroupLayout.Id"/>).</param>
/// <param name="Title">The group's heading.</param>
/// <param name="Rows">The group's rows.</param>
public sealed record KeyHelpGroupModel(string Id, string Title, IReadOnlyList<KeyHelpRowModel> Rows);

/// <summary>A translated row of the key help panel.</summary>
/// <param name="Id">Stable id (see <see cref="KeyHelpRowLayout.Id"/>).</param>
/// <param name="Label">What the row's actions do.</param>
/// <param name="Keys">
/// The alternative bindings: entry <c>i</c> holds the <c>i</c>-th input of each of the row's actions, in action order,
/// e.g. <c>[["I", "K"], ["↑", "↓"]]</c> for boom up / down, shown as "I / K, ↑ / ↓". An action with fewer
/// inputs than the others shows <see cref="KeyHelp.Unbound"/> there.
/// </param>
public sealed record KeyHelpRowModel(string Id, string Label, IReadOnlyList<IReadOnlyList<string>> Keys);

/// <summary>
/// Generates the key help panel from the active device's bindings, so it cannot drift from what the keys really do.
/// The <see cref="Layout"/> lists every <see cref="ControlAction"/> exactly once, in the groups <em>Driving</em>,
/// <em>House &amp; arm</em>, <em>Tool</em> and <em>View</em>.
/// </summary>
public static class KeyHelp
{
    /// <summary>Shown for an action without an input (e.g. one a custom map leaves unbound).</summary>
    public const string Unbound = "–";

    /// <summary>Which actions the panel shows, where and under which labels.</summary>
    public static IReadOnlyList<KeyHelpGroupLayout> Layout { get; } =
    [
        new("driving", TextKeys.HelpGroupDriving,
        [
            new("drive", TextKeys.HelpDrive, [ControlAction.DriveForward, ControlAction.DriveBackward]),
            new("turn", TextKeys.HelpTurn, [ControlAction.TurnLeft, ControlAction.TurnRight]),
        ]),
        new("house-arm", TextKeys.HelpGroupHouseArm,
        [
            new("swing", TextKeys.HelpSwing, [ControlAction.SwingLeft, ControlAction.SwingRight]),
            new("boom", TextKeys.HelpBoom, [ControlAction.BoomRaise, ControlAction.BoomLower]),
            new("stick", TextKeys.HelpStick, [ControlAction.StickIn, ControlAction.StickOut]),
        ]),
        new("tool", TextKeys.HelpGroupTool,
        [
            new("tool", TextKeys.HelpToolCurlDump, [ControlAction.ToolCurl, ControlAction.ToolDump]),
            new("change-tool", TextKeys.HelpChangeTool, [ControlAction.ChangeTool]),
        ]),
        new("view", TextKeys.HelpGroupView,
        [
            new("camera", TextKeys.HelpCamera, [ControlAction.CameraMode]),
            new("key-help", TextKeys.HelpKeyHelp, [ControlAction.KeyHelp]),
            new("garage", TextKeys.HelpGarage, [ControlAction.Garage]),
            new("pause", TextKeys.HelpPause, [ControlAction.Pause]),
        ]),
    ];

    /// <summary>The panel for <paramref name="bindings"/>, in the language of <paramref name="text"/>.</summary>
    public static KeyHelpModel Create(IInputBindings bindings, Translations text)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(text);
        return new(
            text[TextKeys.HelpTitle],
            [.. Layout.Select(group => new KeyHelpGroupModel(
                group.Id,
                text[group.TitleKey],
                [.. group.Rows.Select(row => new KeyHelpRowModel(row.Id, text[row.LabelKey], Alternatives(row.Actions, bindings, text)))]))]);
    }

    // Pairs the actions' inputs by position: the first input of each, then the second of each, and so on.
    private static string[][] Alternatives(IReadOnlyList<ControlAction> actions, IInputBindings bindings, Translations text)
    {
        var labels = actions.Select(action => bindings.LabelsFor(action, text)).ToArray();
        var count = Math.Max(1, labels.Max(list => list.Count));
        return [.. Enumerable.Range(0, count).Select(i => labels.Select(list => i < list.Count ? list[i] : Unbound).ToArray())];
    }
}
