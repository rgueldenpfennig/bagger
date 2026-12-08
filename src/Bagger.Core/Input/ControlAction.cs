namespace Bagger.Core.Input;

/// <summary>
/// What the player wants to do, independent of the input device. A <see cref="KeyMap"/> binds keys to actions;
/// game code reads actions (through <see cref="ControlInput"/>), never raw key codes.
/// </summary>
public enum ControlAction
{
    /// <summary>Drive forward (positive drive axis).</summary>
    DriveForward,

    /// <summary>Drive backward (negative drive axis).</summary>
    DriveBackward,

    /// <summary>Turn the undercarriage left (positive turn axis).</summary>
    TurnLeft,

    /// <summary>Turn the undercarriage right (negative turn axis).</summary>
    TurnRight,

    /// <summary>Swing the house left (positive swing axis).</summary>
    SwingLeft,

    /// <summary>Swing the house right (negative swing axis).</summary>
    SwingRight,

    /// <summary>Raise the boom (positive boom axis).</summary>
    BoomRaise,

    /// <summary>Lower the boom (negative boom axis).</summary>
    BoomLower,

    /// <summary>Pull the stick in toward the machine (negative stick axis).</summary>
    StickIn,

    /// <summary>Push the stick out away from the machine (positive stick axis).</summary>
    StickOut,

    /// <summary>Curl the tool: the cutting edge turns toward the machine (negative tool axis).</summary>
    ToolCurl,

    /// <summary>Dump the tool: the cutting edge turns away from the machine (positive tool axis).</summary>
    ToolDump,

    /// <summary>Cycle through the tools installed on the machine.</summary>
    ChangeTool,

    /// <summary>Switch between the camera modes.</summary>
    CameraMode,

    /// <summary>Open or close the garage menu.</summary>
    Garage,

    /// <summary>Pause the game (inside screens, <c>Escape</c> goes back).</summary>
    Pause,

    /// <summary>Show or hide the key-binding help panel.</summary>
    KeyHelp,
}
