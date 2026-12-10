using Bagger.Core.Localization;

namespace Bagger.Core.Input;

/// <summary>
/// Names of gamepad inputs for players: buttons by what is printed on the pad of the given <see cref="GamepadStyle"/>
/// (<c>A</c>, <c>LB</c>, <c>RT</c> on Xbox-style pads; <c>✕</c>, <c>L1</c>, <c>R2</c> on PlayStation pads), stick and
/// D-pad directions in words with an arrow, e.g. "Left stick ←" / "Linker Stick ←". Words are translated.
/// </summary>
public static class GamepadLabels
{
    /// <summary>The name of <paramref name="input"/> on a pad of <paramref name="style"/>, in the language of <paramref name="text"/>.</summary>
    public static string For(GamepadInput input, Translations text, GamepadStyle style = GamepadStyle.Standard)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (style == GamepadStyle.PlayStation && PlayStation(input) is { } name)
        {
            return name;
        }

        return input switch
        {
            GamepadInput.A => "A",
            GamepadInput.B => "B",
            GamepadInput.X => "X",
            GamepadInput.Y => "Y",
            GamepadInput.LeftBumper => "LB",
            GamepadInput.RightBumper => "RB",
            GamepadInput.LeftTrigger => "LT",
            GamepadInput.RightTrigger => "RT",
            GamepadInput.LeftStickPress => "L3",
            GamepadInput.RightStickPress => "R3",
            GamepadInput.Back => text[TextKeys.PadBack],
            GamepadInput.Start => text[TextKeys.PadStart],
            GamepadInput.Home => text[TextKeys.PadHome],
            GamepadInput.DPadUp => Direction(text, TextKeys.PadDPad, "↑"),
            GamepadInput.DPadDown => Direction(text, TextKeys.PadDPad, "↓"),
            GamepadInput.DPadLeft => Direction(text, TextKeys.PadDPad, "←"),
            GamepadInput.DPadRight => Direction(text, TextKeys.PadDPad, "→"),
            GamepadInput.LeftStickLeft => Direction(text, TextKeys.PadLeftStick, "←"),
            GamepadInput.LeftStickRight => Direction(text, TextKeys.PadLeftStick, "→"),
            GamepadInput.LeftStickUp => Direction(text, TextKeys.PadLeftStick, "↑"),
            GamepadInput.LeftStickDown => Direction(text, TextKeys.PadLeftStick, "↓"),
            GamepadInput.RightStickLeft => Direction(text, TextKeys.PadRightStick, "←"),
            GamepadInput.RightStickRight => Direction(text, TextKeys.PadRightStick, "→"),
            GamepadInput.RightStickUp => Direction(text, TextKeys.PadRightStick, "↑"),
            GamepadInput.RightStickDown => Direction(text, TextKeys.PadRightStick, "↓"),
            _ => throw new ArgumentOutOfRangeException(nameof(input), input, null),
        };
    }

    // The buttons whose PlayStation name differs; Create and Options are printed on the DualSense in English.
    private static string? PlayStation(GamepadInput input) => input switch
    {
        GamepadInput.A => "✕",
        GamepadInput.B => "○",
        GamepadInput.X => "□",
        GamepadInput.Y => "△",
        GamepadInput.LeftBumper => "L1",
        GamepadInput.RightBumper => "R1",
        GamepadInput.LeftTrigger => "L2",
        GamepadInput.RightTrigger => "R2",
        GamepadInput.Back => "Create",
        GamepadInput.Start => "Options",
        GamepadInput.Home => "PS",
        _ => null,
    };

    private static string Direction(Translations text, string key, string arrow) => text.Format(key, ("direction", arrow));
}
