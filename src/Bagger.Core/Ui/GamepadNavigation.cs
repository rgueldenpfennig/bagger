using Bagger.Core.Input;

namespace Bagger.Core.Ui;

/// <summary>
/// Turns gamepad readings into <see cref="NavigationCommand"/>s, like <see cref="ScreenKeyMap"/> does for keys: the
/// D-pad or the left stick moves the focus, <c>A</c> confirms and <c>B</c> goes back. A held direction acts at once,
/// again after <see cref="RepeatDelayMs"/> and then every <see cref="RepeatIntervalMs"/>; <c>A</c> and <c>B</c> act
/// once per press. Call <see cref="Update"/> every frame, also while no screen is open (<c>active</c> false), so a
/// direction or button held when a screen opens acts only after it was released.
/// </summary>
public sealed class GamepadNavigation
{
    /// <summary>Time a direction is held before it repeats, in milliseconds.</summary>
    public const double RepeatDelayMs = 400;

    /// <summary>Time between repeats of a held direction, in milliseconds.</summary>
    public const double RepeatIntervalMs = 120;

    /// <summary>The left stick selects a direction from this deflection on (after the dead zone).</summary>
    public const float StickThreshold = 0.5f;

    private NavigationCommand? _direction;
    private double _nextRepeatMs = double.PositiveInfinity;

    /// <summary>
    /// Reads one frame and adds its commands to <paramref name="commands"/> (at most a direction, then Confirm, then
    /// Back). While <paramref name="active"/> is false nothing is added, and whatever is held then is ignored until
    /// released.
    /// </summary>
    /// <param name="previous">The reading of the previous frame.</param>
    /// <param name="current">This frame's reading.</param>
    /// <param name="timestampMs">This frame's monotonic timestamp in milliseconds.</param>
    /// <param name="active">Whether a screen takes the commands.</param>
    /// <param name="commands">Receives the commands.</param>
    public void Update(GamepadState previous, GamepadState current, double timestampMs, bool active, ICollection<NavigationCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(commands);
        var direction = Direction(current);
        if (!active)
        {
            _direction = direction;
            _nextRepeatMs = double.PositiveInfinity;
            return;
        }

        if (direction != _direction)
        {
            _direction = direction;
            _nextRepeatMs = timestampMs + RepeatDelayMs;
            if (direction is { } pressed)
            {
                commands.Add(pressed);
            }
        }
        else if (direction is { } held && timestampMs >= _nextRepeatMs)
        {
            commands.Add(held);
            // After a long frame, repeat one interval from now instead of catching up.
            _nextRepeatMs += RepeatIntervalMs;
            if (_nextRepeatMs <= timestampMs)
            {
                _nextRepeatMs = timestampMs + RepeatIntervalMs;
            }
        }

        if (current.IsDown(GamepadButton.A) && !previous.IsDown(GamepadButton.A))
        {
            commands.Add(NavigationCommand.Confirm);
        }

        if (current.IsDown(GamepadButton.B) && !previous.IsDown(GamepadButton.B))
        {
            commands.Add(NavigationCommand.Back);
        }
    }

    // The D-pad wins over the stick; on the stick the axis with the larger deflection decides.
    private static NavigationCommand? Direction(GamepadState state)
    {
        if (state.IsDown(GamepadButton.DPadUp))
        {
            return NavigationCommand.Up;
        }

        if (state.IsDown(GamepadButton.DPadDown))
        {
            return NavigationCommand.Down;
        }

        if (state.IsDown(GamepadButton.DPadLeft))
        {
            return NavigationCommand.Left;
        }

        if (state.IsDown(GamepadButton.DPadRight))
        {
            return NavigationCommand.Right;
        }

        var stick = GamepadResponse.RadialDeadZone(state.LeftStick);
        if (MathF.Max(MathF.Abs(stick.X), MathF.Abs(stick.Y)) < StickThreshold)
        {
            return null;
        }

        return MathF.Abs(stick.Y) >= MathF.Abs(stick.X)
            ? stick.Y < 0 ? NavigationCommand.Up : NavigationCommand.Down
            : stick.X < 0 ? NavigationCommand.Left : NavigationCommand.Right;
    }
}
