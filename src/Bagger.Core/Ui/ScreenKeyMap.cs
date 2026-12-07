namespace Bagger.Core.Ui;

/// <summary>Maps keyboard keys (<c>KeyboardEvent.code</c>) to <see cref="NavigationCommand"/>s.</summary>
public static class ScreenKeyMap
{
    /// <summary>
    /// Maps <paramref name="code"/> to a command: arrows move, <c>Tab</c> moves down (with Shift: up),
    /// <c>Enter</c>/<c>Space</c> confirm and <c>Escape</c> goes back. Returns false for other keys.
    /// </summary>
    public static bool TryMap(string code, bool shift, out NavigationCommand command)
    {
        (var mapped, command) = code switch
        {
            "ArrowUp" => (true, NavigationCommand.Up),
            "ArrowDown" => (true, NavigationCommand.Down),
            "ArrowLeft" => (true, NavigationCommand.Left),
            "ArrowRight" => (true, NavigationCommand.Right),
            "Tab" => (true, shift ? NavigationCommand.Up : NavigationCommand.Down),
            "Enter" or "NumpadEnter" or "Space" => (true, NavigationCommand.Confirm),
            "Escape" => (true, NavigationCommand.Back),
            _ => (false, default),
        };
        return mapped;
    }

    /// <summary>
    /// True for commands that a held key may repeat (focus and option movement). Confirm and Back act
    /// once per key press, so holding Enter or Escape cannot trigger them again and again.
    /// </summary>
    public static bool AllowsRepeat(NavigationCommand command) =>
        command is NavigationCommand.Up or NavigationCommand.Down or NavigationCommand.Left or NavigationCommand.Right;
}
