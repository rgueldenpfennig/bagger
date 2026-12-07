namespace Bagger.Core.Ui;

/// <summary>
/// Device-neutral screen navigation. Keyboard, gamepad and touch sources all map onto these, so screens
/// never see raw input. Mouse and touch additionally activate items directly
/// (<see cref="ScreenStack.Activate"/>).
/// </summary>
public enum NavigationCommand
{
    /// <summary>Focus the previous enabled item.</summary>
    Up,

    /// <summary>Focus the next enabled item.</summary>
    Down,

    /// <summary>Select the previous option of the focused option group.</summary>
    Left,

    /// <summary>Select the next option of the focused option group.</summary>
    Right,

    /// <summary>Activate the focused item.</summary>
    Confirm,

    /// <summary>Leave the top screen (see <see cref="Screen"/>'s back action).</summary>
    Back,
}
