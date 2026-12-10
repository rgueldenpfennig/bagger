namespace Bagger.Core.Input;

/// <summary>What happened to a pointer (the browser's <c>pointerdown</c>, <c>pointermove</c>, <c>pointerup</c>, <c>pointercancel</c>).</summary>
public enum PointerPhase
{
    /// <summary>The pointer went down (a finger touched the screen).</summary>
    Down = 0,

    /// <summary>The pointer moved.</summary>
    Move = 1,

    /// <summary>The pointer was released (the finger left the screen).</summary>
    Up = 2,

    /// <summary>The browser stopped tracking the pointer; handled like <see cref="Up"/>.</summary>
    Cancel = 3,
}

/// <summary>The kind of pointer (the browser's <c>pointerType</c>).</summary>
public enum PointerKind
{
    /// <summary>A mouse; also any pointer type the host does not know.</summary>
    Mouse = 0,

    /// <summary>A pen or stylus.</summary>
    Pen = 1,

    /// <summary>A finger on a touch screen; only these work the <see cref="TouchControls"/>.</summary>
    Touch = 2,
}

/// <summary>
/// One pointer event as the host forwards it: which pointer, what happened and where, in CSS pixels from the
/// viewport's top left corner (y points down).
/// </summary>
/// <param name="PointerId">The browser's <c>pointerId</c>; unique among the pointers that are down at the same time.</param>
/// <param name="Phase">What happened.</param>
/// <param name="X">Horizontal position in CSS pixels.</param>
/// <param name="Y">Vertical position in CSS pixels, downward.</param>
/// <param name="Kind">The kind of pointer.</param>
public readonly record struct PointerInput(int PointerId, PointerPhase Phase, float X, float Y, PointerKind Kind)
{
    /// <summary>The number of values per event in the host's flat encoding (see <see cref="Decode"/>).</summary>
    public const int ValuesPerEvent = 5;

    /// <summary>
    /// Reads the host's flat encoding, <see cref="ValuesPerEvent"/> numbers per event (<c>pointerId</c>, phase, x, y,
    /// kind, with phase and kind as the values of <see cref="PointerPhase"/> and <see cref="PointerKind"/>), into
    /// <paramref name="events"/> and returns how many it wrote. An unknown kind counts as <see cref="PointerKind.Mouse"/>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="values"/> is not whole events, an event has an unknown phase, or <paramref name="events"/> is too short.
    /// </exception>
    public static int Decode(ReadOnlySpan<double> values, Span<PointerInput> events)
    {
        if (values.Length % ValuesPerEvent != 0)
        {
            throw new ArgumentException($"Expected {ValuesPerEvent} values per pointer event.", nameof(values));
        }

        var count = values.Length / ValuesPerEvent;
        if (events.Length < count)
        {
            throw new ArgumentException($"Room for {count} pointer events is needed.", nameof(events));
        }

        for (var i = 0; i < count; i++)
        {
            var e = values.Slice(i * ValuesPerEvent, ValuesPerEvent);
            var phase = (PointerPhase)(int)e[1];
            if (!Enum.IsDefined(phase))
            {
                throw new ArgumentException($"Unknown pointer phase {e[1]}.", nameof(values));
            }

            var kind = (PointerKind)(int)e[4];
            events[i] = new((int)e[0], phase, (float)e[2], (float)e[3], Enum.IsDefined(kind) ? kind : PointerKind.Mouse);
        }

        return count;
    }
}
