namespace Bagger.Core.States;

/// <summary>A change of <see cref="GameState"/>, as reported by <see cref="GameStateMachine.Transitioned"/>.</summary>
/// <param name="From">The state that was left.</param>
/// <param name="To">The state that was entered.</param>
public readonly record struct GameStateTransition(GameState From, GameState To);
