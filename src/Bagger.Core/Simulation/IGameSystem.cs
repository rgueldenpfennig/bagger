using Bagger.Core.Timing;

namespace Bagger.Core.Simulation;

/// <summary>
/// The phases of one simulation tick, in the order the <see cref="World"/> runs them. This enum is the one place
/// that defines the update order: input → machine → soil → objects → rules → presentation. A phase may have no
/// systems.
/// </summary>
public enum SystemPhase
{
    /// <summary>Turns the player's devices into <see cref="World.Controls"/> for this tick.</summary>
    Input,

    /// <summary>Moves the machine: drive, joints, tool changes.</summary>
    Machine,

    /// <summary>Updates the soil (digging and dumping change the terrain).</summary>
    Soil,

    /// <summary>Updates loose objects, trucks and markers.</summary>
    Objects,

    /// <summary>Checks job goals and rules against the settled state of the tick.</summary>
    Rules,

    /// <summary>Follows the simulation for display: cameras and other per-tick presentation state.</summary>
    Presentation,
}

/// <summary>
/// One part of the simulation, run by the <see cref="World"/> once per tick in its <see cref="Phase"/>. Systems do
/// not call each other: they share the world's entities and talk through its <see cref="World.Events"/>.
/// </summary>
public interface IGameSystem
{
    /// <summary>When in the tick the system runs. Read once, when the system is added to a world.</summary>
    SystemPhase Phase { get; }

    /// <summary>Advances the system by one fixed step. Must be deterministic.</summary>
    void Update(World world, GameTime time);
}
