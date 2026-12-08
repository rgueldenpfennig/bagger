using System.Numerics;

namespace Bagger.Core.Input;

/// <summary>A button of a gamepad with the browser's <c>standard</c> mapping; the value is its index in <c>Gamepad.buttons</c>.</summary>
public enum GamepadButton
{
    /// <summary>The bottom face button (A, ✕).</summary>
    A = 0,

    /// <summary>The right face button (B, ○).</summary>
    B = 1,

    /// <summary>The left face button (X, □).</summary>
    X = 2,

    /// <summary>The top face button (Y, △).</summary>
    Y = 3,

    /// <summary>The left shoulder button (LB, L1).</summary>
    LeftBumper = 4,

    /// <summary>The right shoulder button (RB, R1).</summary>
    RightBumper = 5,

    /// <summary>The left trigger (LT, L2), analog.</summary>
    LeftTrigger = 6,

    /// <summary>The right trigger (RT, R2), analog.</summary>
    RightTrigger = 7,

    /// <summary>The left center button (Back, View, Select, Share).</summary>
    Back = 8,

    /// <summary>The right center button (Start, Menu, Options).</summary>
    Start = 9,

    /// <summary>Pressing the left stick (L3).</summary>
    LeftStickPress = 10,

    /// <summary>Pressing the right stick (R3).</summary>
    RightStickPress = 11,

    /// <summary>D-pad up.</summary>
    DPadUp = 12,

    /// <summary>D-pad down.</summary>
    DPadDown = 13,

    /// <summary>D-pad left.</summary>
    DPadLeft = 14,

    /// <summary>D-pad right.</summary>
    DPadRight = 15,

    /// <summary>The center (vendor) button.</summary>
    Home = 16,
}

/// <summary>
/// One reading of a gamepad with the browser's <c>standard</c> mapping, as <c>navigator.getGamepads()</c> reports it:
/// four stick axes in [−1, 1] (x to the right, y <em>down</em>) and seventeen button values in [0, 1]. Raw values;
/// <see cref="GamepadResponse"/> applies the dead zones. Immutable.
/// </summary>
public sealed class GamepadState
{
    /// <summary>Axes of the standard mapping: left stick x, y, right stick x, y.</summary>
    public const int AxisCount = 4;

    /// <summary>Buttons of the standard mapping (see <see cref="GamepadButton"/>).</summary>
    public const int ButtonCount = 17;

    /// <summary>A button counts as down from this value on (analog triggers included).</summary>
    public const float PressedThreshold = 0.5f;

    private readonly float[] _axes;
    private readonly float[] _buttons;

    private GamepadState(bool isConnected, float[] axes, float[] buttons)
    {
        IsConnected = isConnected;
        _axes = axes;
        _buttons = buttons;
    }

    /// <summary>No gamepad: not connected, everything at rest.</summary>
    public static GamepadState Disconnected { get; } = new(false, new float[AxisCount], new float[ButtonCount]);

    /// <summary>A connected gamepad at rest.</summary>
    public static GamepadState Idle { get; } = new(true, new float[AxisCount], new float[ButtonCount]);

    /// <summary>Whether a gamepad is connected.</summary>
    public bool IsConnected { get; }

    /// <summary>The left stick, raw (x right, y down).</summary>
    public Vector2 LeftStick => new(_axes[0], _axes[1]);

    /// <summary>The right stick, raw (x right, y down).</summary>
    public Vector2 RightStick => new(_axes[2], _axes[3]);

    /// <summary>The raw value of <paramref name="button"/> in [0, 1].</summary>
    public float Button(GamepadButton button) => _buttons[(int)button];

    /// <summary>True while <paramref name="button"/> is down (value ≥ <see cref="PressedThreshold"/>).</summary>
    public bool IsDown(GamepadButton button) => Button(button) >= PressedThreshold;

    /// <summary>
    /// Reads the host's flat encoding: empty for no gamepad, otherwise the <see cref="AxisCount"/> axes followed by up
    /// to <see cref="ButtonCount"/> button values. Missing buttons are up; values are clamped and NaN counts as 0.
    /// </summary>
    /// <exception cref="ArgumentException">A non-empty encoding has fewer than <see cref="AxisCount"/> values.</exception>
    public static GamepadState FromValues(ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
        {
            return Disconnected;
        }

        if (values.Length < AxisCount)
        {
            throw new ArgumentException($"A gamepad needs at least {AxisCount} axis values.", nameof(values));
        }

        var axes = new float[AxisCount];
        for (var i = 0; i < AxisCount; i++)
        {
            axes[i] = Clamp(values[i], -1, 1);
        }

        var buttons = new float[ButtonCount];
        for (var i = 0; i < ButtonCount && AxisCount + i < values.Length; i++)
        {
            buttons[i] = Clamp(values[AxisCount + i], 0, 1);
        }

        return new(true, axes, buttons);
    }

    /// <summary>A connected gamepad with these sticks (raw, y down) and these buttons fully down (or <paramref name="buttonValues"/>).</summary>
    public static GamepadState Create(Vector2 leftStick = default, Vector2 rightStick = default, params (GamepadButton Button, float Value)[] buttonValues)
    {
        ArgumentNullException.ThrowIfNull(buttonValues);
        Span<double> values = stackalloc double[AxisCount + ButtonCount];
        values[0] = leftStick.X;
        values[1] = leftStick.Y;
        values[2] = rightStick.X;
        values[3] = rightStick.Y;
        foreach (var (button, value) in buttonValues)
        {
            values[AxisCount + (int)button] = value;
        }

        return FromValues(values);
    }

    /// <summary>A connected gamepad at rest except for these buttons, fully down.</summary>
    public static GamepadState WithButtons(params GamepadButton[] buttons)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        return Create(buttonValues: [.. buttons.Select(button => (button, 1f))]);
    }

    private static float Clamp(double value, double min, double max) => double.IsNaN(value) ? 0f : (float)Math.Clamp(value, min, max);
}
