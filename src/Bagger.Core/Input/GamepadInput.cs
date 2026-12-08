namespace Bagger.Core.Input;

/// <summary>
/// An input of a standard gamepad that a <see cref="GamepadMap"/> can bind to an action: a button (same values as
/// <see cref="GamepadButton"/>) or one direction of a stick. Every input gives a value in [0, 1] (see
/// <see cref="GamepadMap.Value(GamepadInput, GamepadState)"/>).
/// </summary>
public enum GamepadInput
{
    /// <summary>The A button.</summary>
    A = GamepadButton.A,

    /// <summary>The B button.</summary>
    B = GamepadButton.B,

    /// <summary>The X button.</summary>
    X = GamepadButton.X,

    /// <summary>The Y button.</summary>
    Y = GamepadButton.Y,

    /// <summary>The left bumper.</summary>
    LeftBumper = GamepadButton.LeftBumper,

    /// <summary>The right bumper.</summary>
    RightBumper = GamepadButton.RightBumper,

    /// <summary>The left trigger (analog).</summary>
    LeftTrigger = GamepadButton.LeftTrigger,

    /// <summary>The right trigger (analog).</summary>
    RightTrigger = GamepadButton.RightTrigger,

    /// <summary>The Back/View button.</summary>
    Back = GamepadButton.Back,

    /// <summary>The Start/Menu button.</summary>
    Start = GamepadButton.Start,

    /// <summary>Pressing the left stick.</summary>
    LeftStickPress = GamepadButton.LeftStickPress,

    /// <summary>Pressing the right stick.</summary>
    RightStickPress = GamepadButton.RightStickPress,

    /// <summary>D-pad up.</summary>
    DPadUp = GamepadButton.DPadUp,

    /// <summary>D-pad down.</summary>
    DPadDown = GamepadButton.DPadDown,

    /// <summary>D-pad left.</summary>
    DPadLeft = GamepadButton.DPadLeft,

    /// <summary>D-pad right.</summary>
    DPadRight = GamepadButton.DPadRight,

    /// <summary>The center (vendor) button.</summary>
    Home = GamepadButton.Home,

    /// <summary>Left stick pushed left.</summary>
    LeftStickLeft = 100,

    /// <summary>Left stick pushed right.</summary>
    LeftStickRight,

    /// <summary>Left stick pushed up (away from the player).</summary>
    LeftStickUp,

    /// <summary>Left stick pulled down (toward the player).</summary>
    LeftStickDown,

    /// <summary>Right stick pushed left.</summary>
    RightStickLeft,

    /// <summary>Right stick pushed right.</summary>
    RightStickRight,

    /// <summary>Right stick pushed up (away from the player).</summary>
    RightStickUp,

    /// <summary>Right stick pulled down (toward the player).</summary>
    RightStickDown,
}
