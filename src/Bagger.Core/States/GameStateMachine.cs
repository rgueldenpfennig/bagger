namespace Bagger.Core.States;

/// <summary>
/// Holds the current <see cref="GameState"/> and enforces the allowed transitions:
/// <c>Boot → MainMenu → Playing ⇄ Paused</c> and <c>Paused → MainMenu</c>.
/// </summary>
public sealed class GameStateMachine
{
    /// <summary>The state the machine starts in.</summary>
    public GameState Current { get; private set; } = GameState.Boot;

    /// <summary>
    /// Raised after every successful transition, so other systems (UI, simulation gating, later game
    /// events) can react without the machine knowing about them.
    /// </summary>
    public event Action<GameStateTransition>? Transitioned;

    /// <summary>True when the transition table allows going from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool IsAllowed(GameState from, GameState to) => (from, to) switch
    {
        (GameState.Boot, GameState.MainMenu) => true,
        (GameState.MainMenu, GameState.Playing) => true,
        (GameState.Playing, GameState.Paused) => true,
        (GameState.Paused, GameState.Playing) => true,
        (GameState.Paused, GameState.MainMenu) => true,
        _ => false,
    };

    /// <summary>True when the machine can go from its current state to <paramref name="to"/>.</summary>
    public bool CanTransitionTo(GameState to) => IsAllowed(Current, to);

    /// <summary>Enters <paramref name="to"/>; returns false (and changes nothing) if the transition is not allowed.</summary>
    public bool TryTransitionTo(GameState to)
    {
        if (!CanTransitionTo(to))
        {
            return false;
        }

        var from = Current;
        Current = to;
        Transitioned?.Invoke(new GameStateTransition(from, to));
        return true;
    }

    /// <summary>Enters <paramref name="to"/>.</summary>
    /// <exception cref="InvalidOperationException">The transition is not allowed.</exception>
    public void TransitionTo(GameState to)
    {
        if (!TryTransitionTo(to))
        {
            throw new InvalidOperationException($"Invalid game state transition: {Current} → {to}.");
        }
    }
}
