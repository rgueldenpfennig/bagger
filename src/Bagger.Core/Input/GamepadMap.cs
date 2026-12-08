using System.Numerics;

namespace Bagger.Core.Input;

/// <summary>
/// Plain data that binds each <see cref="ControlAction"/> to gamepad inputs, like the <see cref="KeyMap"/> does for keys,
/// and reads a <see cref="GamepadState"/> into an <see cref="ActionFrame"/>. Sticks go through a radial dead zone and
/// triggers through a trigger dead zone (see <see cref="GamepadResponse"/>), so partial deflection gives partial axes.
/// Immutable.
/// </summary>
public sealed class GamepadMap
{
    private readonly Dictionary<ControlAction, GamepadInput[]> _bindings = [];

    /// <summary>Creates a map from <paramref name="bindings"/> (action → inputs); missing actions get no inputs.</summary>
    /// <param name="bindings">The inputs of each action.</param>
    /// <param name="stickDeadZone">Radius of the sticks' radial dead zone, in [0, 1).</param>
    /// <param name="triggerDeadZone">Dead zone of the analog triggers, in [0, 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">An input or a dead zone is out of range.</exception>
    public GamepadMap(
        IReadOnlyDictionary<ControlAction, IReadOnlyList<GamepadInput>> bindings,
        float stickDeadZone = GamepadResponse.DefaultStickDeadZone,
        float triggerDeadZone = GamepadResponse.DefaultTriggerDeadZone)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        _ = GamepadResponse.RadialDeadZone(Vector2.Zero, stickDeadZone);
        _ = GamepadResponse.Trigger(0f, triggerDeadZone);
        StickDeadZone = stickDeadZone;
        TriggerDeadZone = triggerDeadZone;
        foreach (var (action, inputs) in bindings)
        {
            ArgumentNullException.ThrowIfNull(inputs, nameof(bindings));
            foreach (var input in inputs)
            {
                if (!Enum.IsDefined(input))
                {
                    throw new ArgumentOutOfRangeException(nameof(bindings), input, $"Action {action} has an unknown gamepad input.");
                }
            }

            _bindings[action] = [.. inputs.Distinct()];
        }
    }

    /// <summary>
    /// The default layout, following the ISO operator pattern of real excavators (ISO 10968): the left stick swings the
    /// house (← →) and moves the stick (↑ out, ↓ in); the right stick moves the boom (↑ lower, ↓ raise) and the tool
    /// (← curl, → dump). The triggers drive (right forward, left backward) and the bumpers turn. Y changes the tool,
    /// X the camera, Back opens the garage and Start pauses. The key help has no gamepad button.
    /// </summary>
    public static GamepadMap Default { get; } = new(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>>
    {
        [ControlAction.SwingLeft] = [GamepadInput.LeftStickLeft],
        [ControlAction.SwingRight] = [GamepadInput.LeftStickRight],
        [ControlAction.StickOut] = [GamepadInput.LeftStickUp],
        [ControlAction.StickIn] = [GamepadInput.LeftStickDown],
        [ControlAction.BoomLower] = [GamepadInput.RightStickUp],
        [ControlAction.BoomRaise] = [GamepadInput.RightStickDown],
        [ControlAction.ToolCurl] = [GamepadInput.RightStickLeft],
        [ControlAction.ToolDump] = [GamepadInput.RightStickRight],
        [ControlAction.DriveForward] = [GamepadInput.RightTrigger],
        [ControlAction.DriveBackward] = [GamepadInput.LeftTrigger],
        [ControlAction.TurnRight] = [GamepadInput.RightBumper],
        [ControlAction.TurnLeft] = [GamepadInput.LeftBumper],
        [ControlAction.ChangeTool] = [GamepadInput.Y],
        [ControlAction.CameraMode] = [GamepadInput.X],
        [ControlAction.Garage] = [GamepadInput.Back],
        [ControlAction.Pause] = [GamepadInput.Start],
    });

    /// <summary>Radius of the sticks' radial dead zone.</summary>
    public float StickDeadZone { get; }

    /// <summary>Dead zone of the analog triggers.</summary>
    public float TriggerDeadZone { get; }

    /// <summary>The inputs bound to <paramref name="action"/> (empty when none).</summary>
    public IReadOnlyList<GamepadInput> InputsFor(ControlAction action) => _bindings.TryGetValue(action, out var inputs) ? inputs : [];

    /// <summary>
    /// The value of <paramref name="input"/> in [0, 1]: a stick direction after the radial dead zone, a trigger after the
    /// trigger dead zone, any other button as it is reported. 0 when no gamepad is connected.
    /// </summary>
    public float Value(GamepadInput input, GamepadState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return input switch
        {
            GamepadInput.LeftStickLeft => MathF.Max(0f, -Left(state).X),
            GamepadInput.LeftStickRight => MathF.Max(0f, Left(state).X),
            GamepadInput.LeftStickUp => MathF.Max(0f, -Left(state).Y),
            GamepadInput.LeftStickDown => MathF.Max(0f, Left(state).Y),
            GamepadInput.RightStickLeft => MathF.Max(0f, -Right(state).X),
            GamepadInput.RightStickRight => MathF.Max(0f, Right(state).X),
            GamepadInput.RightStickUp => MathF.Max(0f, -Right(state).Y),
            GamepadInput.RightStickDown => MathF.Max(0f, Right(state).Y),
            GamepadInput.LeftTrigger or GamepadInput.RightTrigger => GamepadResponse.Trigger(state.Button((GamepadButton)input), TriggerDeadZone),
            _ => state.Button((GamepadButton)input),
        };
    }

    /// <summary>The value of <paramref name="action"/> in [0, 1]: the largest value of its inputs.</summary>
    public float Value(ControlAction action, GamepadState state)
    {
        var value = 0f;
        foreach (var input in InputsFor(action))
        {
            value = MathF.Max(value, Value(input, state));
        }

        return value;
    }

    /// <summary>True while <paramref name="action"/> is held (value ≥ <see cref="ActionFrame.HeldThreshold"/>).</summary>
    public bool IsHeld(ControlAction action, GamepadState state) => Value(action, state) >= ActionFrame.HeldThreshold;

    /// <summary>True when <paramref name="action"/> is held in <paramref name="current"/> but was not in <paramref name="previous"/>.</summary>
    public bool WasPressed(ControlAction action, GamepadState previous, GamepadState current) =>
        IsHeld(action, current) && !IsHeld(action, previous);

    /// <summary>
    /// The gamepad's action frame: axes and held actions from <paramref name="current"/>, pressed actions from the
    /// change since <paramref name="previous"/>.
    /// </summary>
    public ActionFrame Read(GamepadState previous, GamepadState current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        Span<float> values = stackalloc float[ActionFrame.ActionCount];
        var pressed = ActionSet.Empty;
        for (var i = 0; i < values.Length; i++)
        {
            var action = (ControlAction)i;
            values[i] = Value(action, current);
            if (values[i] >= ActionFrame.HeldThreshold && !IsHeld(action, previous))
            {
                pressed = pressed.With(action);
            }
        }

        return ActionFrame.FromValues(values, pressed);
    }

    /// <summary>
    /// True when the player used the gamepad between two readings: a button went down, or a stick or trigger left its
    /// dead zone. Holding still and noise inside the dead zones do not count, so an untouched pad never takes over.
    /// </summary>
    public bool HasActivity(GamepadState previous, GamepadState current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        if (!current.IsConnected)
        {
            return false;
        }

        for (var i = 0; i < GamepadState.ButtonCount; i++)
        {
            var button = (GamepadButton)i;
            if (current.IsDown(button) && !previous.IsDown(button))
            {
                return true;
            }
        }

        return LeftOut(current) && !LeftOut(previous)
            || RightOut(current) && !RightOut(previous)
            || TriggerOut(current, GamepadButton.LeftTrigger) && !TriggerOut(previous, GamepadButton.LeftTrigger)
            || TriggerOut(current, GamepadButton.RightTrigger) && !TriggerOut(previous, GamepadButton.RightTrigger);
    }

    private Vector2 Left(GamepadState state) => GamepadResponse.RadialDeadZone(state.LeftStick, StickDeadZone);

    private Vector2 Right(GamepadState state) => GamepadResponse.RadialDeadZone(state.RightStick, StickDeadZone);

    private bool LeftOut(GamepadState state) => Left(state) != Vector2.Zero;

    private bool RightOut(GamepadState state) => Right(state) != Vector2.Zero;

    private bool TriggerOut(GamepadState state, GamepadButton trigger) => GamepadResponse.Trigger(state.Button(trigger), TriggerDeadZone) > 0f;
}
