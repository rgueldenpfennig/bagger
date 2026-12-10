using System.Numerics;
using System.Text.Json.Serialization;

namespace Bagger.Core.Input;

/// <summary>What the left joystick of the <see cref="TouchControls"/> does; the right one always moves boom and tool.</summary>
public enum TouchMode
{
    /// <summary>The left joystick swings the house (← →) and moves the stick (↑ out, ↓ in), as on a gamepad.</summary>
    [JsonStringEnumMemberName("work")]
    Work,

    /// <summary>The left joystick drives: ↑ ↓ throttle forward and backward, ← → steer left and right.</summary>
    [JsonStringEnumMemberName("drive")]
    Drive,
}

/// <summary>
/// Joystick math of the touch controls. Pure functions; screen offsets point right and down, deflections right and up.
/// </summary>
public static class TouchJoystick
{
    /// <summary>
    /// The offset of a touch at (<paramref name="x"/>, <paramref name="y"/>) from the center of <paramref name="stick"/>,
    /// in units of its radius and in screen directions (x right, y down). It is clamped to the radius, so a finger beyond
    /// the edge gives full deflection in its direction.
    /// </summary>
    public static Vector2 Offset(TouchControlBounds stick, float x, float y)
    {
        var offset = (new Vector2(x, y) - stick.Center) / stick.Radius;
        var length = offset.Length();
        return !float.IsFinite(length) ? Vector2.Zero
            : length > 1f ? offset / length
            : offset;
    }

    /// <summary>
    /// The deflection a knob <paramref name="offset"/> (see <see cref="Offset"/>) gives: a radial dead zone around the
    /// center (see <see cref="GamepadResponse.RadialDeadZone"/>), with y turned upward, so pushing up gives +1.
    /// </summary>
    public static Vector2 Deflection(Vector2 offset, float deadZone = TouchControls.DeadZone) =>
        GamepadResponse.RadialDeadZone(new(offset.X, -offset.Y), deadZone);
}

/// <summary>
/// The on-screen joysticks and buttons for phones and tablets (see <see cref="TouchLayout"/>): turns the touches the host
/// forwards (<see cref="PointerInput"/>) into an <see cref="ActionFrame"/> with the same layout as the gamepad. Each touch
/// is bound to the control it went down on until it is released, so both joysticks and a button work at the same time and
/// a finger sliding off a joystick keeps steering it; a touch that starts on no control, or on a control another touch
/// holds, controls nothing. Only <see cref="PointerKind.Touch"/> pointers count.
/// </summary>
public sealed class TouchControls
{
    /// <summary>Radius of a joystick's dead zone, as a share of its radius.</summary>
    public const float DeadZone = GamepadResponse.DefaultStickDeadZone;

    private static readonly TouchControlId[] Buttons = [TouchControlId.ChangeTool, TouchControlId.Camera, TouchControlId.Garage, TouchControlId.Pause];

    private readonly Dictionary<int, TouchControlId> _pointers = [];
    private Vector2 _left;
    private Vector2 _right;
    private ActionSet _pressed;

    /// <summary>Creates the controls with <paramref name="layout"/>, in <see cref="TouchMode.Work"/>.</summary>
    public TouchControls(TouchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        Layout = layout;
    }

    /// <summary>Where the controls sit.</summary>
    public TouchLayout Layout { get; private set; }

    /// <summary>What the left joystick does; the Drive ⇄ Work button switches it.</summary>
    public TouchMode Mode { get; private set; }

    /// <summary>The left joystick's knob offset in screen directions (see <see cref="TouchJoystick.Offset"/>); zero when released.</summary>
    public Vector2 LeftKnob => _left;

    /// <summary>The right joystick's knob offset in screen directions; zero when released.</summary>
    public Vector2 RightKnob => _right;

    /// <summary>The controls a touch holds, one bit per <see cref="TouchControlId"/> (bit = 1 &lt;&lt; id).</summary>
    public int ActiveControls { get; private set; }

    /// <summary>The number of touches bound to a control.</summary>
    public int BoundPointers => _pointers.Count;

    /// <summary>Uses <paramref name="layout"/> from now on, e.g. after the viewport changed; every touch is released.</summary>
    public void SetLayout(TouchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ReleaseAll();
        Layout = layout;
    }

    /// <summary>
    /// Handles one pointer event. A touch going down on a free control binds to it: a joystick follows it, the mode button
    /// switches <see cref="Mode"/>, and the other buttons are pressed for the next <see cref="Read"/>. Moves of a bound
    /// touch move its joystick; releasing it frees the control and centers a joystick. Mouse and pen are ignored.
    /// </summary>
    public void Handle(in PointerInput input)
    {
        if (input.Kind != PointerKind.Touch)
        {
            return;
        }

        switch (input.Phase)
        {
            case PointerPhase.Down:
                Release(input.PointerId);
                Bind(input);
                break;
            case PointerPhase.Move:
                if (_pointers.TryGetValue(input.PointerId, out var control))
                {
                    MoveKnob(control, input.X, input.Y);
                }

                break;
            default:
                Release(input.PointerId);
                break;
        }
    }

    /// <summary>
    /// The actions of the controls for the next step: the joysticks' axes (mapped by <see cref="Mode"/>), the held buttons,
    /// and the buttons pressed since the last call.
    /// </summary>
    public ActionFrame Read()
    {
        Span<float> values = stackalloc float[ActionFrame.ActionCount];
        Map(Mode, TouchJoystick.Deflection(_left), TouchJoystick.Deflection(_right), values);
        foreach (var id in Buttons)
        {
            if (IsActive(id))
            {
                values[(int)ActionOf(id)] = 1f;
            }
        }

        var frame = ActionFrame.FromValues(values, _pressed);
        _pressed = ActionSet.Empty;
        return frame;
    }

    /// <summary>Releases every touch and forgets pending presses, e.g. when a menu opens or another device takes over.</summary>
    public void ReleaseAll()
    {
        _pointers.Clear();
        ActiveControls = 0;
        _left = Vector2.Zero;
        _right = Vector2.Zero;
        _pressed = ActionSet.Empty;
    }

    /// <summary>
    /// Writes the joysticks' actions into <paramref name="values"/> (one value in [0, 1] per <see cref="ControlAction"/>,
    /// see <see cref="ActionFrame.FromValues"/>), like the gamepad's ISO layout: the right joystick moves the boom
    /// (↑ lower, ↓ raise) and the tool (← curl, → dump); the left one swings (← →) and moves the stick (↑ out, ↓ in) in
    /// <see cref="TouchMode.Work"/>, and drives (↑ forward, ↓ backward) and steers (← left, → right) in
    /// <see cref="TouchMode.Drive"/>. Deflections point right and up (see <see cref="TouchJoystick.Deflection"/>).
    /// </summary>
    public static void Map(TouchMode mode, Vector2 left, Vector2 right, Span<float> values)
    {
        if (mode == TouchMode.Drive)
        {
            Split(left.Y, values, ControlAction.DriveForward, ControlAction.DriveBackward);
            Split(left.X, values, ControlAction.TurnRight, ControlAction.TurnLeft);
        }
        else
        {
            Split(left.Y, values, ControlAction.StickOut, ControlAction.StickIn);
            Split(left.X, values, ControlAction.SwingRight, ControlAction.SwingLeft);
        }

        Split(right.Y, values, ControlAction.BoomLower, ControlAction.BoomRaise);
        Split(right.X, values, ControlAction.ToolDump, ControlAction.ToolCurl);
    }

    /// <summary>The action of a button control; null for the joysticks and the mode button.</summary>
    public static ControlAction? ActionFor(TouchControlId id) => id switch
    {
        TouchControlId.ChangeTool => ControlAction.ChangeTool,
        TouchControlId.Camera => ControlAction.CameraMode,
        TouchControlId.Garage => ControlAction.Garage,
        TouchControlId.Pause => ControlAction.Pause,
        _ => null,
    };

    /// <summary>Whether a touch holds control <paramref name="id"/>.</summary>
    public bool IsActive(TouchControlId id) => (ActiveControls & Bit(id)) != 0;

    private static ControlAction ActionOf(TouchControlId id) => ActionFor(id)!.Value;

    private static int Bit(TouchControlId id) => 1 << (int)id;

    private static void Split(float value, Span<float> values, ControlAction positive, ControlAction negative)
    {
        values[(int)positive] = MathF.Max(0f, value);
        values[(int)negative] = MathF.Max(0f, -value);
    }

    private void Bind(in PointerInput input)
    {
        if (Layout.HitTest(input.X, input.Y) is not { } control || IsActive(control))
        {
            return;
        }

        _pointers[input.PointerId] = control;
        ActiveControls |= Bit(control);
        if (control == TouchControlId.Mode)
        {
            Mode = Mode == TouchMode.Work ? TouchMode.Drive : TouchMode.Work;
        }
        else if (ActionFor(control) is { } action)
        {
            _pressed = _pressed.With(action);
        }
        else
        {
            MoveKnob(control, input.X, input.Y);
        }
    }

    private void MoveKnob(TouchControlId control, float x, float y)
    {
        if (control == TouchControlId.LeftStick)
        {
            _left = TouchJoystick.Offset(Layout[control], x, y);
        }
        else if (control == TouchControlId.RightStick)
        {
            _right = TouchJoystick.Offset(Layout[control], x, y);
        }
    }

    private void Release(int pointerId)
    {
        if (!_pointers.Remove(pointerId, out var control))
        {
            return;
        }

        ActiveControls &= ~Bit(control);
        if (control == TouchControlId.LeftStick)
        {
            _left = Vector2.Zero;
        }
        else if (control == TouchControlId.RightStick)
        {
            _right = Vector2.Zero;
        }
    }
}
