using System.Diagnostics.CodeAnalysis;

namespace Bagger.Core.Ui;

/// <summary>
/// The open screens, bottom to top. Only the top screen receives navigation and activation; a modal
/// screen anywhere on the stack blocks game input. Every visible change bumps <see cref="Version"/>,
/// which lets <see cref="UiPresenter"/> skip unchanged frames cheaply.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "It is a stack of screens; the name is the design vocabulary (S2).")]
public sealed class ScreenStack
{
    private readonly List<Screen> _screens = [];

    /// <summary>Number of open screens.</summary>
    public int Count => _screens.Count;

    /// <summary>The top screen, or null when no screen is open.</summary>
    public Screen? Top => _screens.Count > 0 ? _screens[^1] : null;

    /// <summary>The open screens, bottom to top.</summary>
    public IReadOnlyList<Screen> Screens => _screens;

    /// <summary>True while any modal screen is open.</summary>
    public bool IsModalOpen => _screens.Exists(screen => screen.IsModal);

    /// <summary>Increases whenever anything the top screen's view model shows may have changed.</summary>
    public long Version { get; private set; }

    /// <summary>
    /// Raised when <see cref="Handle"/>, <see cref="Activate"/> or <see cref="FocusItem"/> did something on the top
    /// screen, e.g. to play a menu sound for every input device. Commands and clicks that change nothing raise nothing.
    /// </summary>
    public event Action<ScreenFeedback>? Feedback;

    /// <summary>Opens <paramref name="screen"/> on top.</summary>
    /// <exception cref="InvalidOperationException">The screen is already on a stack.</exception>
    public void Push(Screen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        if (screen.Owner is not null)
        {
            throw new InvalidOperationException($"Screen '{screen.Id}' is already open.");
        }

        screen.Owner = this;
        screen.Changed = OnChanged;
        _screens.Add(screen);
        OnChanged();
    }

    /// <summary>Closes the top screen and returns it.</summary>
    /// <exception cref="InvalidOperationException">No screen is open.</exception>
    public Screen Pop()
    {
        var top = Top ?? throw new InvalidOperationException("No screen is open.");
        _screens.RemoveAt(_screens.Count - 1);
        top.Owner = null;
        top.Changed = null;
        OnChanged();
        return top;
    }

    /// <summary>
    /// Replaces every open screen with <c>rebuild(screen)</c>, e.g. to show it in a new language. Each new
    /// screen keeps the focus on the item with the same id when it has one. Returning the same screen keeps it.
    /// </summary>
    /// <exception cref="InvalidOperationException">A new screen is already on a stack.</exception>
    public void ReplaceAll(Func<Screen, Screen> rebuild)
    {
        ArgumentNullException.ThrowIfNull(rebuild);
        for (var i = 0; i < _screens.Count; i++)
        {
            var old = _screens[i];
            var replacement = rebuild(old) ?? throw new InvalidOperationException($"No replacement for screen '{old.Id}'.");
            if (ReferenceEquals(replacement, old))
            {
                continue;
            }

            if (replacement.Owner is not null)
            {
                throw new InvalidOperationException($"Screen '{replacement.Id}' is already open.");
            }

            if (old.FocusedItem is { } focused)
            {
                replacement.Focus(focused.Id);
            }

            old.Owner = null;
            old.Changed = null;
            replacement.Owner = this;
            replacement.Changed = OnChanged;
            _screens[i] = replacement;
        }

        OnChanged();
    }

    /// <summary>
    /// Sends <paramref name="command"/> to the top screen. Back runs the screen's back action, or closes
    /// it if it has none. Returns true if anything happened.
    /// </summary>
    public bool Handle(NavigationCommand command)
    {
        var top = Top;
        if (top is null)
        {
            return false;
        }

        if (command != NavigationCommand.Back)
        {
            if (!top.Handle(command))
            {
                return false;
            }
        }
        else if (!top.TryRunBackAction())
        {
            Pop();
        }

        Feedback?.Invoke(command switch
        {
            NavigationCommand.Up or NavigationCommand.Down => ScreenFeedback.FocusMoved,
            NavigationCommand.Left or NavigationCommand.Right => ScreenFeedback.OptionChanged,
            NavigationCommand.Confirm => ScreenFeedback.Confirmed,
            _ => ScreenFeedback.Back,
        });
        return true;
    }

    /// <summary>
    /// Focuses and activates an item of the top screen (mouse and touch). Clicks on a screen that is no
    /// longer on top, unknown items and disabled items are ignored. Returns true if anything happened.
    /// </summary>
    /// <param name="screenId">Screen the clicked item belongs to.</param>
    /// <param name="itemId">The clicked item.</param>
    /// <param name="option">For option groups the clicked option index; otherwise -1.</param>
    public bool Activate(string screenId, string itemId, int option = -1)
    {
        var top = Top;
        if (top is null || top.Id != screenId || !top.Activate(itemId, option))
        {
            return false;
        }

        Feedback?.Invoke(ScreenFeedback.Confirmed);
        return true;
    }

    /// <summary>
    /// Focuses an item of the top screen because the pointer moved onto it (mouse hover). Items of a screen that is
    /// no longer on top, unknown and disabled items are ignored. Returns true if the focus moved.
    /// </summary>
    /// <param name="screenId">Screen the hovered item belongs to.</param>
    /// <param name="itemId">The hovered item.</param>
    public bool FocusItem(string screenId, string itemId)
    {
        var top = Top;
        if (top is null || top.Id != screenId)
        {
            return false;
        }

        var before = top.FocusedItem;
        if (!top.Focus(itemId) || ReferenceEquals(before, top.FocusedItem))
        {
            return false;
        }

        Feedback?.Invoke(ScreenFeedback.FocusMoved);
        return true;
    }

    /// <summary>The view model of the top screen, or null when no screen is open.</summary>
    public ScreenViewModel? CreateViewModel()
    {
        var top = Top;
        if (top is null)
        {
            return null;
        }

        var items = new ScreenItemViewModel[top.Items.Count];
        for (var i = 0; i < items.Length; i++)
        {
            var item = top.Items[i];
            items[i] = item is OptionGroupItem group
                ? new(item.Id, item.Kind, item.Label, item.Enabled, group.Options, group.Selected)
                : new(item.Id, item.Kind, item.Label, item.Enabled, [], -1);
        }

        return new ScreenViewModel(top.Id, top.Title, top.IsModal, items, top.FocusedItem?.Id);
    }

    private void OnChanged() => Version++;
}
