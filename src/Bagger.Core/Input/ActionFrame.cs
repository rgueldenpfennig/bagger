namespace Bagger.Core.Input;

/// <summary>
/// The device-neutral action layer for one simulation step: every input source (keyboard, gamepad, later touch)
/// produces one frame, and the frames are combined with <see cref="Merge"/> before the game reads them. Axes are analog
/// values in [−1, 1] with the signs of <see cref="ControlInput"/>; buttons are held or pressed (pressed only in the
/// first step after they went down). Game code reads actions only, never devices.
/// </summary>
/// <param name="Drive">Forward (+) or backward (−).</param>
/// <param name="Turn">Turn the undercarriage left (+) or right (−).</param>
/// <param name="Swing">Swing the house left (+) or right (−).</param>
/// <param name="Boom">Raise (+) or lower (−) the boom.</param>
/// <param name="Stick">Push the stick out (+) or pull it in (−).</param>
/// <param name="Tool">Dump (+) or curl (−) the tool.</param>
/// <param name="Held">Actions whose input is held (an analog input counts from half deflection).</param>
/// <param name="Pressed">Actions whose input went down since the previous step.</param>
public readonly record struct ActionFrame(
    float Drive,
    float Turn,
    float Swing,
    float Boom,
    float Stick,
    float Tool,
    ActionSet Held,
    ActionSet Pressed)
{
    /// <summary>The number of <see cref="ControlAction"/>s, the length of the value spans of <see cref="FromValues"/>.</summary>
    public static int ActionCount { get; } = Enum.GetValues<ControlAction>().Length;

    /// <summary>An analog input counts as held from this value on.</summary>
    public const float HeldThreshold = 0.5f;

    /// <summary>No input: every axis at rest, nothing held or pressed.</summary>
    public static ActionFrame None => default;

    /// <summary>True while an input of <paramref name="action"/> is held.</summary>
    public bool IsHeld(ControlAction action) => Held.Contains(action);

    /// <summary>True in the first step after an input of <paramref name="action"/> went down.</summary>
    public bool WasPressed(ControlAction action) => Pressed.Contains(action);

    /// <summary>The machine's commands: the axes plus the tool change and camera buttons.</summary>
    public ControlInput Controls =>
        new(Drive, Turn, Swing, Boom, Stick, Tool, WasPressed(ControlAction.ChangeTool), WasPressed(ControlAction.CameraMode));

    /// <summary>
    /// A frame from one source's analog value of each action (index = <see cref="ControlAction"/>, each in [0, 1]):
    /// an axis is its positive action's value minus its negative one's (opposing inputs cancel), and an action is held
    /// from <see cref="HeldThreshold"/> on.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="values"/> does not hold one value per action.</exception>
    public static ActionFrame FromValues(ReadOnlySpan<float> values, ActionSet pressed)
    {
        if (values.Length != ActionCount)
        {
            throw new ArgumentException($"Expected {ActionCount} values, one per action.", nameof(values));
        }

        var held = ActionSet.Empty;
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] >= HeldThreshold)
            {
                held = held.With((ControlAction)i);
            }
        }

        return new(
            Axis(values, ControlAction.DriveForward, ControlAction.DriveBackward),
            Axis(values, ControlAction.TurnLeft, ControlAction.TurnRight),
            Axis(values, ControlAction.SwingLeft, ControlAction.SwingRight),
            Axis(values, ControlAction.BoomRaise, ControlAction.BoomLower),
            Axis(values, ControlAction.StickOut, ControlAction.StickIn),
            Axis(values, ControlAction.ToolDump, ControlAction.ToolCurl),
            held,
            pressed);
    }

    /// <summary>
    /// Combines two sources: on each axis the value with the larger absolute value wins (on a tie,
    /// <paramref name="first"/>'s), and the held and pressed actions of both count.
    /// </summary>
    public static ActionFrame Merge(in ActionFrame first, in ActionFrame second) => new(
        Larger(first.Drive, second.Drive),
        Larger(first.Turn, second.Turn),
        Larger(first.Swing, second.Swing),
        Larger(first.Boom, second.Boom),
        Larger(first.Stick, second.Stick),
        Larger(first.Tool, second.Tool),
        first.Held | second.Held,
        first.Pressed | second.Pressed);

    private static float Axis(ReadOnlySpan<float> values, ControlAction positive, ControlAction negative) =>
        Math.Clamp(Clamp01(values[(int)positive]) - Clamp01(values[(int)negative]), -1f, 1f);

    private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Clamp(value, 0f, 1f);

    private static float Larger(float first, float second) => MathF.Abs(second) > MathF.Abs(first) ? second : first;
}
