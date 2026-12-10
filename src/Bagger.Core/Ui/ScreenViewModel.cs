namespace Bagger.Core.Ui;

/// <summary>What the HTML renderer shows for the top screen. Serialized with <see cref="ScreenJson"/>.</summary>
/// <param name="Id">Screen id (<c>data-testid="screen-&lt;id&gt;"</c>).</param>
/// <param name="Title">Heading; also labels the dialog.</param>
/// <param name="Modal">Whether the screen blocks game input.</param>
/// <param name="Items">Items in display order.</param>
/// <param name="FocusedItem">Id of the focused item, or null when no item is enabled.</param>
public sealed record ScreenViewModel(
    string Id,
    string Title,
    bool Modal,
    IReadOnlyList<ScreenItemViewModel> Items,
    string? FocusedItem);

/// <summary>One item of a <see cref="ScreenViewModel"/>.</summary>
/// <param name="Id">Item id (<c>data-testid="item-&lt;screen&gt;-&lt;item&gt;"</c>).</param>
/// <param name="Kind">How to draw the item.</param>
/// <param name="Label">Text shown to the player.</param>
/// <param name="Enabled">Whether the item can be focused and activated.</param>
/// <param name="Options">Option labels of an option group, or step labels of a slider; empty for other items.</param>
/// <param name="Selected">Selected option index of an option group or slider; -1 for other items.</param>
public sealed record ScreenItemViewModel(
    string Id,
    ScreenItemKind Kind,
    string Label,
    bool Enabled,
    IReadOnlyList<string> Options,
    int Selected);
