namespace Bagger.Core.Input;

/// <summary>
/// Immutable keyboard snapshot for one simulation step. Keys are identified by the browser's
/// <c>KeyboardEvent.code</c> (layout-independent, e.g. <c>"KeyW"</c>, <c>"ArrowLeft"</c>, <c>"Space"</c>).
/// </summary>
/// <param name="Held">Keys currently held down.</param>
/// <param name="Pressed">Keys that went down since the previous step (edge-triggered).</param>
public sealed record InputState(IReadOnlySet<string> Held, IReadOnlySet<string> Pressed)
{
    /// <summary>An input state with no keys held or pressed.</summary>
    public static InputState None { get; } = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>True while <paramref name="code"/> is held.</summary>
    public bool IsHeld(string code) => Held.Contains(code);

    /// <summary>True only in the first step after <paramref name="code"/> went down.</summary>
    public bool WasPressed(string code) => Pressed.Contains(code);
}
