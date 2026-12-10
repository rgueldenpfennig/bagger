namespace Bagger.Core.Input;

/// <summary>A kind of input device the player controls the game with.</summary>
public enum InputDevice
{
    /// <summary>A keyboard, read through a <see cref="KeyMap"/>.</summary>
    Keyboard,

    /// <summary>A gamepad with the browser's <c>standard</c> mapping, read through a <see cref="GamepadMap"/>.</summary>
    Gamepad,

    /// <summary>A touch screen, worked with the on-screen <see cref="TouchControls"/>.</summary>
    Touch,
}
