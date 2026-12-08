using Bagger.Core.Excavators;

namespace Bagger.Core.Input;

/// <summary>
/// The player's commands for one simulation step, device-neutral. Axes are analog values in [−1, 1]: keys give
/// exactly −1, 0 or +1, while gamepad sticks and triggers (and later touch joysticks) give partial values. The machine scales its
/// target speeds with them. Signs follow the joint conventions: positive raises, turns left or extends.
/// </summary>
/// <param name="Drive">Forward (+) or backward (−).</param>
/// <param name="Turn">Turn the undercarriage left (+) or right (−).</param>
/// <param name="Swing">Swing the house left (+) or right (−).</param>
/// <param name="Boom">Raise (+) or lower (−) the boom.</param>
/// <param name="Stick">Push the stick out (+) or pull it in (−).</param>
/// <param name="Tool">Dump (+) or curl (−) the tool.</param>
/// <param name="ChangeTool">Cycle to the next installed tool this step.</param>
/// <param name="ToggleCamera">Switch the camera mode this step.</param>
public readonly record struct ControlInput(
    float Drive,
    float Turn,
    float Swing,
    float Boom,
    float Stick,
    float Tool,
    bool ChangeTool = false,
    bool ToggleCamera = false)
{
    /// <summary>No command: every axis at rest, no button pressed.</summary>
    public static ControlInput None => default;

    /// <summary>The axis that drives joint <paramref name="kind"/>.</summary>
    public float this[JointKind kind] => kind switch
    {
        JointKind.Swing => Swing,
        JointKind.Boom => Boom,
        JointKind.Stick => Stick,
        JointKind.Tool => Tool,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Reads the keyboard through <paramref name="keyMap"/> (see <see cref="KeyMap.Read"/>).</summary>
    public static ControlInput FromKeys(InputState input, KeyMap keyMap)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(keyMap);
        return keyMap.Read(input).Controls;
    }
}
