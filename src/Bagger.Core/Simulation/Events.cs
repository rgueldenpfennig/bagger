using Bagger.Core.Excavators;
using Bagger.Core.States;

namespace Bagger.Core.Simulation;

/// <summary>The top-level game state changed (e.g. the player paused).</summary>
/// <param name="From">The state that was left.</param>
/// <param name="To">The state that was entered.</param>
public readonly record struct GameStateChanged(GameState From, GameState To) : IGameEvent;

/// <summary>A machine was spawned: at the start, or respawned from the garage.</summary>
/// <param name="Machine">The new machine's entity.</param>
/// <param name="UndercarriageId">Its undercarriage's catalog id.</param>
/// <param name="ToolId">Its tool's catalog id.</param>
public readonly record struct MachineSpawned(EntityId Machine, string UndercarriageId, string ToolId) : IGameEvent;

/// <summary>A machine's tool was swapped in place, without a respawn.</summary>
/// <param name="Machine">The machine's entity.</param>
/// <param name="ToolId">The new tool's catalog id.</param>
public readonly record struct ToolChanged(EntityId Machine, string ToolId) : IGameEvent;

/// <summary>A limited joint came to rest against one of its limits.</summary>
/// <param name="Machine">The machine's entity.</param>
/// <param name="Joint">Which joint.</param>
/// <param name="IsMaximum">True at the highest angle, false at the lowest.</param>
public readonly record struct JointLimitReached(EntityId Machine, JointKind Joint, bool IsMaximum) : IGameEvent;
