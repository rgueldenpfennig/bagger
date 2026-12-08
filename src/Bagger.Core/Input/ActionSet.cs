namespace Bagger.Core.Input;

/// <summary>An allocation-free set of <see cref="ControlAction"/>s (one bit per action).</summary>
public readonly record struct ActionSet
{
    private readonly uint _bits;

    private ActionSet(uint bits) => _bits = bits;

    /// <summary>The empty set.</summary>
    public static ActionSet Empty => default;

    /// <summary>True when the set has no action.</summary>
    public bool IsEmpty => _bits == 0;

    /// <summary>True when <paramref name="action"/> is in the set.</summary>
    public bool Contains(ControlAction action) => (_bits & Bit(action)) != 0;

    /// <summary>This set plus <paramref name="action"/>.</summary>
    public ActionSet With(ControlAction action) => new(_bits | Bit(action));

    /// <summary>The actions in either set.</summary>
    public static ActionSet operator |(ActionSet left, ActionSet right) => new(left._bits | right._bits);

    /// <summary>The actions in <paramref name="left"/> that are not in <paramref name="right"/>.</summary>
    public static ActionSet operator -(ActionSet left, ActionSet right) => new(left._bits & ~right._bits);

    /// <summary>Same as <see cref="op_BitwiseOr"/>.</summary>
    public static ActionSet BitwiseOr(ActionSet left, ActionSet right) => left | right;

    /// <summary>Same as <see cref="op_Subtraction"/>.</summary>
    public static ActionSet Subtract(ActionSet left, ActionSet right) => left - right;

    private static uint Bit(ControlAction action) => 1u << (int)action;
}
