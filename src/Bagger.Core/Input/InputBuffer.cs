namespace Bagger.Core.Input;

/// <summary>
/// Collects asynchronous key events between simulation steps and turns them into
/// one <see cref="InputState"/> per step.
/// </summary>
public sealed class InputBuffer
{
    private readonly HashSet<string> _held = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pressed = new(StringComparer.Ordinal);

    /// <summary>Keys currently held down.</summary>
    public IReadOnlyCollection<string> Held => _held;

    /// <summary>Records a key going down. Auto-repeat events for a held key are ignored.</summary>
    public void KeyDown(string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        if (_held.Add(code))
        {
            _pressed.Add(code);
        }
    }

    /// <summary>Records a key going up.</summary>
    public void KeyUp(string code)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        _held.Remove(code);
    }

    /// <summary>Releases all keys, e.g. when the window loses focus.</summary>
    public void Clear()
    {
        _held.Clear();
        _pressed.Clear();
    }

    /// <summary>Returns the input for the next step and resets the edge-triggered keys.</summary>
    public InputState Consume()
    {
        var state = new InputState(
            new HashSet<string>(_held, StringComparer.Ordinal),
            new HashSet<string>(_pressed, StringComparer.Ordinal));
        _pressed.Clear();
        return state;
    }
}
