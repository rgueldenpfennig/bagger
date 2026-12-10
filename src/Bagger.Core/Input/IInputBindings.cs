using Bagger.Core.Localization;

namespace Bagger.Core.Input;

/// <summary>
/// The bindings of one input device, as players see them: which keys (or gamepad inputs, later touch controls)
/// trigger each <see cref="ControlAction"/>. The key help is generated from the active device's bindings, so it
/// always matches what the device really does.
/// </summary>
public interface IInputBindings
{
    /// <summary>The device these bindings belong to.</summary>
    InputDevice Device { get; }

    /// <summary>Player-readable names of the inputs that trigger <paramref name="action"/>, in binding order; empty when unbound.</summary>
    IReadOnlyList<string> LabelsFor(ControlAction action, Translations text);
}

/// <summary>The keyboard's bindings: the keys of a <see cref="Input.KeyMap"/>, named by <see cref="KeyLabels"/>.</summary>
/// <param name="keyMap">The keys bound to each action.</param>
public sealed class KeyboardBindings(KeyMap keyMap) : IInputBindings
{
    /// <summary>The key map whose keys are shown.</summary>
    public KeyMap KeyMap { get; } = keyMap ?? throw new ArgumentNullException(nameof(keyMap));

    /// <inheritdoc />
    public InputDevice Device => InputDevice.Keyboard;

    /// <inheritdoc />
    public IReadOnlyList<string> LabelsFor(ControlAction action, Translations text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. KeyMap.KeysFor(action).Select(code => KeyLabels.For(code, text))];
    }
}

/// <summary>
/// The gamepad's bindings: the inputs of a <see cref="Input.GamepadMap"/>, named by <see cref="GamepadLabels"/> as
/// they are printed on a pad of <see cref="Style"/>.
/// </summary>
/// <param name="gamepadMap">The inputs bound to each action.</param>
/// <param name="style">Which button names the pad shows.</param>
public sealed class GamepadBindings(GamepadMap gamepadMap, GamepadStyle style = GamepadStyle.Standard) : IInputBindings
{
    /// <summary>The gamepad map whose inputs are shown.</summary>
    public GamepadMap GamepadMap { get; } = gamepadMap ?? throw new ArgumentNullException(nameof(gamepadMap));

    /// <summary>Which button names the pad shows.</summary>
    public GamepadStyle Style { get; } = style;

    /// <inheritdoc />
    public InputDevice Device => InputDevice.Gamepad;

    /// <inheritdoc />
    public IReadOnlyList<string> LabelsFor(ControlAction action, Translations text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. GamepadMap.InputsFor(action).Select(input => GamepadLabels.For(input, text, Style))];
    }
}
