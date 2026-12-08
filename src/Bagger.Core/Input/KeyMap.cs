namespace Bagger.Core.Input;

/// <summary>
/// Plain data that binds each <see cref="ControlAction"/> to one or more keys (<c>KeyboardEvent.code</c>).
/// Several keys may trigger the same action; an action without keys simply never fires. Immutable, so one map can
/// be shared by the shell and the scene.
/// </summary>
public sealed class KeyMap
{
    private readonly Dictionary<ControlAction, string[]> _bindings = [];

    /// <summary>Creates a map from <paramref name="bindings"/> (action → keys); missing actions get no keys.</summary>
    /// <exception cref="ArgumentException">A key code is null or empty.</exception>
    public KeyMap(IReadOnlyDictionary<ControlAction, IReadOnlyList<string>> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        foreach (var (action, keys) in bindings)
        {
            ArgumentNullException.ThrowIfNull(keys, nameof(bindings));
            foreach (var key in keys)
            {
                if (string.IsNullOrEmpty(key))
                {
                    throw new ArgumentException($"Action {action} has an empty key code.", nameof(bindings));
                }
            }

            _bindings[action] = [.. keys.Distinct(StringComparer.Ordinal)];
        }
    }

    /// <summary>
    /// The default arcade layout: <c>WASD</c> drives, <c>Q</c>/<c>E</c> swing, and the right-hand cluster
    /// (<c>I J K L U O</c>, or the arrow keys for boom and stick) works like a joystick. All functions can be used
    /// at the same time; there are no modes. <c>H</c> shows or hides the key help.
    /// </summary>
    public static KeyMap Default { get; } = new(new Dictionary<ControlAction, IReadOnlyList<string>>
    {
        [ControlAction.DriveForward] = ["KeyW"],
        [ControlAction.DriveBackward] = ["KeyS"],
        [ControlAction.TurnLeft] = ["KeyA"],
        [ControlAction.TurnRight] = ["KeyD"],
        [ControlAction.SwingLeft] = ["KeyQ"],
        [ControlAction.SwingRight] = ["KeyE"],
        [ControlAction.BoomRaise] = ["KeyI", "ArrowUp"],
        [ControlAction.BoomLower] = ["KeyK", "ArrowDown"],
        [ControlAction.StickIn] = ["KeyJ", "ArrowLeft"],
        [ControlAction.StickOut] = ["KeyL", "ArrowRight"],
        [ControlAction.ToolCurl] = ["KeyU"],
        [ControlAction.ToolDump] = ["KeyO"],
        [ControlAction.ChangeTool] = ["KeyT"],
        [ControlAction.CameraMode] = ["KeyC"],
        [ControlAction.Garage] = ["KeyM"],
        [ControlAction.Pause] = ["Escape", "KeyP"],
        [ControlAction.KeyHelp] = ["KeyH"],
    });

    /// <summary>The keys bound to <paramref name="action"/> (empty when none).</summary>
    public IReadOnlyList<string> KeysFor(ControlAction action) => _bindings.TryGetValue(action, out var keys) ? keys : [];

    /// <summary>True when <paramref name="code"/> triggers <paramref name="action"/>.</summary>
    public bool IsBound(ControlAction action, string code) => KeysFor(action).Contains(code, StringComparer.Ordinal);

    /// <summary>True while any key of <paramref name="action"/> is held.</summary>
    public bool IsHeld(ControlAction action, InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        foreach (var key in KeysFor(action))
        {
            if (input.IsHeld(key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True in the step after any key of <paramref name="action"/> went down.</summary>
    public bool WasPressed(ControlAction action, InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        foreach (var key in KeysFor(action))
        {
            if (input.WasPressed(key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The keyboard's action frame for one step: held keys give their actions the value 1 (so axes are −1, 0 or +1;
    /// opposing keys cancel), keys that went down give pressed actions.
    /// </summary>
    public ActionFrame Read(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Span<float> values = stackalloc float[ActionFrame.ActionCount];
        var pressed = ActionSet.Empty;
        for (var i = 0; i < values.Length; i++)
        {
            var action = (ControlAction)i;
            values[i] = IsHeld(action, input) ? 1f : 0f;
            if (WasPressed(action, input))
            {
                pressed = pressed.With(action);
            }
        }

        return ActionFrame.FromValues(values, pressed);
    }

    /// <summary>
    /// An axis from two opposing actions: +1 while only <paramref name="positive"/> is held, −1 while only
    /// <paramref name="negative"/> is held, 0 when neither or both are held (opposing keys cancel).
    /// </summary>
    public float Axis(ControlAction positive, ControlAction negative, InputState input) =>
        (IsHeld(positive, input) ? 1f : 0f) - (IsHeld(negative, input) ? 1f : 0f);
}
