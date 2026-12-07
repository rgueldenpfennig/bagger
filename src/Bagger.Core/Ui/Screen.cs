namespace Bagger.Core.Ui;

/// <summary>
/// One menu-like screen: a title, a list of items and the focused item. Screens hold no rendering code;
/// <see cref="ScreenStack.CreateViewModel"/> turns the top one into a <see cref="ScreenViewModel"/>.
/// </summary>
public sealed class Screen
{
    private readonly ScreenItem[] _items;
    private readonly Action? _onBack;
    private int _focusedIndex = -1;

    /// <param name="id">Identifier, unique among screens (used in <c>data-testid</c>s and activation).</param>
    /// <param name="title">Heading shown to the player; also labels the dialog.</param>
    /// <param name="items">Items in display order; ids must be unique.</param>
    /// <param name="onBack">
    /// Runs on <see cref="NavigationCommand.Back"/>. When null, Back closes the screen.
    /// </param>
    /// <param name="isModal">Whether the screen blocks game input while it is on the stack.</param>
    public Screen(string id, string title, IReadOnlyList<ScreenItem> items, Action? onBack = null, bool isModal = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(items);
        _items = [.. items];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in _items)
        {
            ArgumentNullException.ThrowIfNull(item, nameof(items));
            if (!ids.Add(item.Id))
            {
                throw new ArgumentException($"Duplicate item id '{item.Id}' on screen '{id}'.", nameof(items));
            }

            item.Changed = OnItemChanged;
        }

        Id = id;
        Title = title;
        _onBack = onBack;
        IsModal = isModal;
        _focusedIndex = NextEnabled(-1, +1);
    }

    /// <summary>Identifier, unique among screens.</summary>
    public string Id { get; }

    /// <summary>Heading shown to the player.</summary>
    public string Title { get; }

    /// <summary>Whether the screen blocks game input while it is on the stack.</summary>
    public bool IsModal { get; }

    /// <summary>Items in display order.</summary>
    public IReadOnlyList<ScreenItem> Items => _items;

    /// <summary>The focused item, or null when no item is enabled.</summary>
    public ScreenItem? FocusedItem => _focusedIndex >= 0 ? _items[_focusedIndex] : null;

    /// <summary>Raised when anything the view model shows changes; set by the owning <see cref="ScreenStack"/>.</summary>
    internal Action? Changed { get; set; }

    /// <summary>The stack the screen is on, if any.</summary>
    internal ScreenStack? Owner { get; set; }

    /// <summary>Focuses the item with <paramref name="itemId"/>; returns false if it is unknown or disabled.</summary>
    public bool Focus(string itemId)
    {
        var index = IndexOf(itemId);
        if (index < 0 || !_items[index].Enabled)
        {
            return false;
        }

        SetFocus(index);
        return true;
    }

    /// <summary>Handles a command other than Back; returns true if anything happened.</summary>
    internal bool Handle(NavigationCommand command) => command switch
    {
        NavigationCommand.Up => MoveFocus(-1),
        NavigationCommand.Down => MoveFocus(+1),
        NavigationCommand.Left => FocusedItem?.Step(-1) ?? false,
        NavigationCommand.Right => FocusedItem?.Step(+1) ?? false,
        NavigationCommand.Confirm => FocusedItem?.Activate(-1) ?? false,
        _ => false,
    };

    /// <summary>Runs the back action; returns false if the screen has none (the stack then closes it).</summary>
    internal bool TryRunBackAction()
    {
        if (_onBack is null)
        {
            return false;
        }

        _onBack();
        return true;
    }

    /// <summary>Focuses and activates an item directly (mouse/touch); returns true if anything happened.</summary>
    internal bool Activate(string itemId, int option)
    {
        var index = IndexOf(itemId);
        if (index < 0 || !_items[index].Enabled)
        {
            return false;
        }

        var focusChanged = SetFocus(index);
        return _items[index].Activate(option) || focusChanged;
    }

    private bool MoveFocus(int direction)
    {
        var next = NextEnabled(_focusedIndex, direction);
        return next >= 0 && SetFocus(next);
    }

    private bool SetFocus(int index)
    {
        if (index == _focusedIndex)
        {
            return false;
        }

        _focusedIndex = index;
        Changed?.Invoke();
        return true;
    }

    // The next enabled item after `from` in `direction`, wrapping around; `from` itself counts last,
    // so a single enabled item stays focused. -1 when no item is enabled.
    private int NextEnabled(int from, int direction)
    {
        var count = _items.Length;
        for (var step = 1; step <= count; step++)
        {
            var index = (((from + (direction * step)) % count) + count) % count;
            if (_items[index].Enabled)
            {
                return index;
            }
        }

        return -1;
    }

    private void OnItemChanged()
    {
        // A disabled item cannot keep the focus; an item enabled on a screen without focus takes it.
        if (_focusedIndex < 0 || !_items[_focusedIndex].Enabled)
        {
            _focusedIndex = NextEnabled(_focusedIndex, +1);
        }

        Changed?.Invoke();
    }

    private int IndexOf(string itemId) => Array.FindIndex(_items, item => item.Id == itemId);
}
