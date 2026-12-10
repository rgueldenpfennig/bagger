using System.Numerics;

namespace Bagger.Core.Input;

/// <summary>An on-screen touch control. The value is its bit in <see cref="TouchControls.ActiveControls"/>.</summary>
public enum TouchControlId
{
    /// <summary>The left joystick: swing and stick, or drive and steer in <see cref="TouchMode.Drive"/>.</summary>
    LeftStick = 0,

    /// <summary>The right joystick: boom and tool.</summary>
    RightStick = 1,

    /// <summary>The button that switches between <see cref="TouchMode.Work"/> and <see cref="TouchMode.Drive"/>.</summary>
    Mode = 2,

    /// <summary>The button that changes the tool.</summary>
    ChangeTool = 3,

    /// <summary>The button that switches the camera view.</summary>
    Camera = 4,

    /// <summary>The button that opens the garage.</summary>
    Garage = 5,

    /// <summary>The button that pauses the game.</summary>
    Pause = 6,
}

/// <summary>Where a touch control sits, in CSS pixels from the viewport's top left corner.</summary>
/// <param name="Id">Which control.</param>
/// <param name="X">Left edge.</param>
/// <param name="Y">Top edge.</param>
/// <param name="Width">Width; a joystick's diameter.</param>
/// <param name="Height">Height; a joystick's diameter.</param>
public readonly record struct TouchControlBounds(TouchControlId Id, float X, float Y, float Width, float Height)
{
    /// <summary>Whether the control is a joystick (a circle) rather than a button (a rectangle).</summary>
    public bool IsJoystick => Id is TouchControlId.LeftStick or TouchControlId.RightStick;

    /// <summary>The center.</summary>
    public Vector2 Center => new(X + (Width / 2), Y + (Height / 2));

    /// <summary>A joystick's radius: how far its knob moves for full deflection.</summary>
    public float Radius => MathF.Min(Width, Height) / 2;

    /// <summary>Right edge.</summary>
    public float Right => X + Width;

    /// <summary>Bottom edge.</summary>
    public float Bottom => Y + Height;

    /// <summary>Whether a touch at (<paramref name="x"/>, <paramref name="y"/>) hits the control: inside a joystick's circle or a button's rectangle.</summary>
    public bool Contains(float x, float y) => IsJoystick
        ? Vector2.DistanceSquared(new(x, y), Center) <= Radius * Radius
        : x >= X && x <= Right && y >= Y && y <= Bottom;

    /// <summary>Whether the bounding rectangles of both controls overlap.</summary>
    public bool Overlaps(TouchControlBounds other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>
/// Where the touch controls sit for one viewport size, laid out like the two joysticks in a real cab: the left joystick
/// in the lower left corner with the Drive ⇄ Work button next to it, the right joystick in the lower right corner with
/// the tool and camera buttons next to it, and the garage and pause buttons in the upper right corner. The upper left
/// corner stays free for the HUD (<see cref="CoversHud"/>). Every control is at least <see cref="MinSize"/> CSS pixels
/// in each direction. Immutable.
/// </summary>
public sealed class TouchLayout
{
    /// <summary>The smallest width and height of a control in CSS pixels (the usual minimum touch target).</summary>
    public const float MinSize = 44;

    /// <summary>The smallest joystick radius in CSS pixels.</summary>
    public const float MinJoystickRadius = 48;

    /// <summary>The largest joystick radius in CSS pixels (tablets).</summary>
    public const float MaxJoystickRadius = 88;

    /// <summary>A joystick's radius as a share of the viewport's shorter side, between the minimum and the maximum.</summary>
    public const float JoystickRadiusShare = 0.2f;

    /// <summary>Width of a button in CSS pixels; long enough for the German labels.</summary>
    public const float ButtonWidth = 80;

    /// <summary>Height of a button in CSS pixels.</summary>
    public const float ButtonHeight = 48;

    /// <summary>Distance of the joysticks and their buttons from the viewport's left, right and bottom edges.</summary>
    public const float EdgeMargin = 16;

    /// <summary>Distance of the garage and pause buttons from the top and right edges (as the corner garage button).</summary>
    public const float CornerMargin = 8;

    /// <summary>Space between neighboring controls.</summary>
    public const float Gap = 8;

    /// <summary>Height of the area at the top left kept free for the HUD (it is at most half the viewport wide).</summary>
    public const float HudReserveHeight = 112;

    private readonly TouchControlBounds[] _controls;

    private TouchLayout(float width, float height, TouchControlBounds[] controls)
    {
        Width = width;
        Height = height;
        _controls = controls;
    }

    /// <summary>The viewport's width in CSS pixels.</summary>
    public float Width { get; }

    /// <summary>The viewport's height in CSS pixels.</summary>
    public float Height { get; }

    /// <summary>Every control, in the order of <see cref="TouchControlId"/>.</summary>
    public IReadOnlyList<TouchControlBounds> Controls => _controls;

    /// <summary>
    /// Whether <paramref name="control"/> reaches into the area at the top left kept free for the HUD: the left half of
    /// the viewport, <see cref="HudReserveHeight"/> high. No control of the layout does.
    /// </summary>
    public bool CoversHud(TouchControlBounds control) => control.X < Width / 2 && control.Y < HudReserveHeight;

    /// <summary>Lays the controls out for a viewport of <paramref name="width"/> × <paramref name="height"/> CSS pixels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A size is not a positive number.</exception>
    public static TouchLayout Create(float width, float height)
    {
        if (!(width > 0) || float.IsInfinity(width))
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The viewport needs a positive width.");
        }

        if (!(height > 0) || float.IsInfinity(height))
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The viewport needs a positive height.");
        }

        var radius = Math.Clamp(MathF.Min(width, height) * JoystickRadiusShare, MinJoystickRadius, MaxJoystickRadius);
        var diameter = radius * 2;
        var stickTop = height - EdgeMargin - diameter;
        var buttonBottomRow = height - EdgeMargin - ButtonHeight;
        var rightStickLeft = width - EdgeMargin - diameter;
        var pauseLeft = width - CornerMargin - ButtonWidth;
        var changeToolLeft = rightStickLeft - Gap - ButtonWidth;
        return new(width, height,
        [
            new(TouchControlId.LeftStick, EdgeMargin, stickTop, diameter, diameter),
            new(TouchControlId.RightStick, rightStickLeft, stickTop, diameter, diameter),
            new(TouchControlId.Mode, EdgeMargin + diameter + Gap, buttonBottomRow, ButtonWidth, ButtonHeight),
            new(TouchControlId.ChangeTool, changeToolLeft, buttonBottomRow, ButtonWidth, ButtonHeight),
            new(TouchControlId.Camera, changeToolLeft, buttonBottomRow - Gap - ButtonHeight, ButtonWidth, ButtonHeight),
            new(TouchControlId.Garage, pauseLeft - Gap - ButtonWidth, CornerMargin, ButtonWidth, ButtonHeight),
            new(TouchControlId.Pause, pauseLeft, CornerMargin, ButtonWidth, ButtonHeight),
        ]);
    }

    /// <summary>The bounds of control <paramref name="id"/>.</summary>
    public TouchControlBounds this[TouchControlId id] => _controls[(int)id];

    /// <summary>The control a touch at (<paramref name="x"/>, <paramref name="y"/>) hits, or null when it hits none.</summary>
    public TouchControlId? HitTest(float x, float y)
    {
        foreach (var control in _controls)
        {
            if (control.Contains(x, y))
            {
                return control.Id;
            }
        }

        return null;
    }
}
