namespace Bagger.Core.Ui;

/// <summary>Kind of a <see cref="ScreenItem"/>, which tells the renderer how to draw it.</summary>
public enum ScreenItemKind
{
    /// <summary>A push button (<see cref="ButtonItem"/>).</summary>
    Button,

    /// <summary>A choice of one option out of several (<see cref="OptionGroupItem"/>).</summary>
    OptionGroup,

    /// <summary>Read-only text such as an error message (<see cref="TextItem"/>).</summary>
    Text,

    /// <summary>Unobtrusive read-only text such as the game's version (<see cref="NoteItem"/>).</summary>
    Note,

    /// <summary>A value on a scale of steps, such as a volume (<see cref="SliderItem"/>).</summary>
    Slider,
}

/// <summary>An interactive entry on a <see cref="Screen"/>.</summary>
public abstract class ScreenItem
{
    private bool _enabled;

    /// <param name="id">Identifier, unique within its screen (used in <c>data-testid</c>s and activation).</param>
    /// <param name="label">Text shown to the player.</param>
    /// <param name="enabled">Whether the item can be focused and activated.</param>
    protected ScreenItem(string id, string label, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(label);
        Id = id;
        Label = label;
        _enabled = enabled;
    }

    /// <summary>Identifier, unique within its screen.</summary>
    public string Id { get; }

    /// <summary>Text shown to the player.</summary>
    public string Label { get; }

    /// <summary>How the renderer draws this item.</summary>
    public abstract ScreenItemKind Kind { get; }

    /// <summary>Whether the item can be focused and activated. Disabled items are skipped by navigation.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled != value)
            {
                _enabled = value;
                Changed?.Invoke();
            }
        }
    }

    /// <summary>Raised when anything the view model shows changes; set by the owning <see cref="Screen"/>.</summary>
    internal Action? Changed { get; set; }

    /// <summary>Handles Confirm or a direct activation; returns true if anything happened.</summary>
    /// <param name="option">Option index chosen directly (mouse/touch), or -1 for none.</param>
    internal abstract bool Activate(int option);

    /// <summary>Handles Left (<paramref name="delta"/> = -1) or Right (+1); returns true if anything happened.</summary>
    internal virtual bool Step(int delta) => false;

    /// <summary>Raises <see cref="Changed"/>.</summary>
    protected void OnChanged() => Changed?.Invoke();
}

/// <summary>A push button that runs an action when activated.</summary>
/// <param name="id">Identifier, unique within its screen.</param>
/// <param name="label">Text shown to the player.</param>
/// <param name="onActivate">Runs when the button is confirmed, clicked or tapped.</param>
/// <param name="enabled">Whether the button can be focused and activated.</param>
public sealed class ButtonItem(string id, string label, Action onActivate, bool enabled = true)
    : ScreenItem(id, label, enabled)
{
    private readonly Action _onActivate = onActivate ?? throw new ArgumentNullException(nameof(onActivate));

    /// <inheritdoc />
    public override ScreenItemKind Kind => ScreenItemKind.Button;

    internal override bool Activate(int option)
    {
        _onActivate();
        return true;
    }
}

/// <summary>
/// An item that selects exactly one of several options (<see cref="OptionGroupItem"/>, <see cref="SliderItem"/>).
/// Left/Right step through the options, stopping at the ends, and mouse/touch pick an option directly.
/// </summary>
public abstract class ChoiceItem : ScreenItem
{
    private readonly Action<int>? _onChanged;

    /// <param name="id">Identifier, unique within its screen.</param>
    /// <param name="label">Text shown to the player.</param>
    /// <param name="options">Option labels; at least one.</param>
    /// <param name="selected">Index of the initially selected option.</param>
    /// <param name="onChanged">Receives the new index whenever the selection changes.</param>
    /// <param name="enabled">Whether the item can be focused and changed.</param>
    protected ChoiceItem(
        string id,
        string label,
        IReadOnlyList<string> options,
        int selected,
        Action<int>? onChanged,
        bool enabled)
        : base(id, label, enabled)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfZero(options.Count, nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegative(selected);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(selected, options.Count);
        Options = [.. options];
        Selected = selected;
        _onChanged = onChanged;
    }

    /// <summary>Option labels.</summary>
    public IReadOnlyList<string> Options { get; }

    /// <summary>Index of the selected option.</summary>
    public int Selected { get; private set; }

    /// <summary>Selects option <paramref name="index"/>; returns false if it was already selected.</summary>
    public bool Select(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Options.Count);
        if (index == Selected)
        {
            return false;
        }

        Selected = index;
        OnChanged();
        _onChanged?.Invoke(index);
        return true;
    }

    internal override bool Step(int delta)
    {
        var target = Selected + delta;
        return target >= 0 && target < Options.Count && Select(target);
    }

    /// <summary>Selects a directly picked <paramref name="option"/>; false when it is out of range or already selected.</summary>
    private protected bool Pick(int option) => option < Options.Count && Select(option);
}

/// <summary>
/// A choice of exactly one option. Left/Right step through the options (stopping at the ends), Confirm
/// cycles to the next one, and mouse/touch pick an option directly.
/// </summary>
/// <param name="id">Identifier, unique within its screen.</param>
/// <param name="label">Text shown to the player.</param>
/// <param name="options">Option labels; at least one.</param>
/// <param name="selected">Index of the initially selected option.</param>
/// <param name="onChanged">Receives the new index whenever the selection changes.</param>
/// <param name="enabled">Whether the group can be focused and changed.</param>
public sealed class OptionGroupItem(
    string id,
    string label,
    IReadOnlyList<string> options,
    int selected = 0,
    Action<int>? onChanged = null,
    bool enabled = true)
    : ChoiceItem(id, label, options, selected, onChanged, enabled)
{
    /// <inheritdoc />
    public override ScreenItemKind Kind => ScreenItemKind.OptionGroup;

    internal override bool Activate(int option) =>
        option >= 0 ? Pick(option) : Select((Selected + 1) % Options.Count);
}

/// <summary>
/// A value on a scale of steps, e.g. a volume from "0 %" to "100 %": the options are the steps in rising order and only
/// the selected one is shown, between a decrease and an increase control. Left/Right step down and up (stopping at the
/// ends) and mouse/touch pick a step directly (the renderer's controls pick the neighbors). Confirm does nothing, so
/// a slider is never wrapped from its top to its bottom by accident.
/// </summary>
/// <param name="id">Identifier, unique within its screen.</param>
/// <param name="label">Text shown to the player.</param>
/// <param name="steps">Labels of the steps, lowest first; at least one.</param>
/// <param name="selected">Index of the initially selected step.</param>
/// <param name="onChanged">Receives the new index whenever the value changes.</param>
/// <param name="enabled">Whether the slider can be focused and changed.</param>
public sealed class SliderItem(
    string id,
    string label,
    IReadOnlyList<string> steps,
    int selected = 0,
    Action<int>? onChanged = null,
    bool enabled = true)
    : ChoiceItem(id, label, steps, selected, onChanged, enabled)
{
    /// <inheritdoc />
    public override ScreenItemKind Kind => ScreenItemKind.Slider;

    internal override bool Activate(int option) => option >= 0 && Pick(option);
}

/// <summary>
/// Read-only text on a screen, e.g. an error message. It is never focused or activated; screen readers
/// announce it when it appears.
/// </summary>
/// <param name="id">Identifier, unique within its screen.</param>
/// <param name="text">Text shown to the player.</param>
public sealed class TextItem(string id, string text) : ScreenItem(id, text, enabled: false)
{
    /// <inheritdoc />
    public override ScreenItemKind Kind => ScreenItemKind.Text;

    internal override bool Activate(int option) => false;
}

/// <summary>
/// Unobtrusive read-only text on a screen, e.g. the game's version. Unlike a <see cref="TextItem"/> it is not
/// announced when it appears; it is never focused or activated.
/// </summary>
/// <param name="id">Identifier, unique within its screen.</param>
/// <param name="text">Text shown to the player.</param>
public sealed class NoteItem(string id, string text) : ScreenItem(id, text, enabled: false)
{
    /// <inheritdoc />
    public override ScreenItemKind Kind => ScreenItemKind.Note;

    internal override bool Activate(int option) => false;
}
