namespace Bagger.Core.Ui;

/// <summary>
/// What a navigation did on the top screen, whatever input caused it (a <see cref="NavigationCommand"/>, a click
/// or tap, or the pointer moving onto an item); see <see cref="ScreenStack.Feedback"/>. Used for menu sounds.
/// </summary>
public enum ScreenFeedback
{
    /// <summary>Another item got the focus.</summary>
    FocusMoved,

    /// <summary>The focused option group selected another option.</summary>
    OptionChanged,

    /// <summary>An item was confirmed (Confirm, or a click or tap on it).</summary>
    Confirmed,

    /// <summary>The player went back (Back).</summary>
    Back,
}
