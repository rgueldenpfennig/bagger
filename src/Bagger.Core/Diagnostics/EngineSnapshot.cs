namespace Bagger.Core.Diagnostics;

/// <summary>Read-only engine state, exposed to browser tests via <c>window.bagger.getState()</c>.</summary>
/// <param name="Tick">Simulation steps executed.</param>
/// <param name="Frame">Frames rendered.</param>
/// <param name="Width">Drawing-buffer width in device pixels.</param>
/// <param name="Height">Drawing-buffer height in device pixels.</param>
/// <param name="HeldKeys">Keys currently held (<c>KeyboardEvent.code</c>), sorted ordinally.</param>
/// <param name="DrawCalls">Draw calls issued in the last rendered frame.</param>
/// <param name="Triangles">Triangles drawn in the last rendered frame.</param>
public sealed record EngineSnapshot(
    long Tick,
    long Frame,
    int Width,
    int Height,
    IReadOnlyList<string> HeldKeys,
    int DrawCalls,
    int Triangles);
