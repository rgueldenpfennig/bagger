using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Simulation;

/// <summary>
/// Everything the simulation is made of: the entities (the excavator now; objects, trucks and markers later), the
/// systems that update them and the game events they raise. <see cref="Update"/> runs every system once per tick in
/// the fixed order of <see cref="SystemPhase"/>, then delivers the tick's events. Entities are kept in ascending id
/// order, so iterating them never depends on hash order. Lightweight on purpose: not a full ECS.
/// </summary>
public sealed class World
{
    private readonly List<WorldEntity> _entities = [];
    private readonly List<IGameSystem> _systems = [];
    private readonly List<SystemPhase> _phases = [];
    private int _lastId;

    /// <summary>Creates an empty world.</summary>
    /// <param name="recentEventCapacity">How many delivered events <see cref="GameEvents.GetRecent"/> keeps.</param>
    public World(int recentEventCapacity = GameEvents.DefaultRecentCapacity)
    {
        Events = new GameEvents(recentEventCapacity);
    }

    /// <summary>The entities in ascending id order (which is spawn order).</summary>
    public IReadOnlyList<WorldEntity> Entities => _entities;

    /// <summary>The systems in the order they run.</summary>
    public IReadOnlyList<IGameSystem> Systems => _systems;

    /// <summary>The game-event queue; delivered at the end of every tick.</summary>
    public GameEvents Events { get; }

    /// <summary>The tick that is running, or between ticks the next one.</summary>
    public long Tick { get; private set; }

    /// <summary>The player's commands for this tick, set by the <see cref="SystemPhase.Input"/> phase.</summary>
    public ControlInput Controls { get; set; }

    /// <summary>Adds <paramref name="entity"/> and returns its new id (never one used before).</summary>
    public EntityId Spawn(object entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var id = new EntityId(++_lastId);
        _entities.Add(new WorldEntity(id, entity));
        return id;
    }

    /// <summary>Removes the entity <paramref name="id"/>; returns false if there is none.</summary>
    public bool Despawn(EntityId id)
    {
        var index = IndexOf(id);
        if (index < 0)
        {
            return false;
        }

        _entities.RemoveAt(index);
        return true;
    }

    /// <summary>True when the entity <paramref name="id"/> exists.</summary>
    public bool Contains(EntityId id) => IndexOf(id) >= 0;

    /// <summary>The entity <paramref name="id"/>.</summary>
    /// <exception cref="KeyNotFoundException">There is no such entity, or it is not a <typeparamref name="T"/>.</exception>
    public T Get<T>(EntityId id)
        where T : class
    {
        var index = IndexOf(id);
        return index >= 0 && _entities[index].Value is T entity
            ? entity
            : throw new KeyNotFoundException($"There is no {typeof(T).Name} with id {id}.");
    }

    /// <summary>
    /// Adds <paramref name="system"/> after every system of the same or an earlier phase, so systems run by phase
    /// and, within a phase, in the order they were added.
    /// </summary>
    public void AddSystem(IGameSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var phase = system.Phase;
        var index = _phases.Count;
        while (index > 0 && _phases[index - 1] > phase)
        {
            index--;
        }

        _systems.Insert(index, system);
        _phases.Insert(index, phase);
    }

    /// <summary>
    /// Runs one tick: every system in order, then delivers the events published during the tick (and those
    /// published since the last delivery).
    /// </summary>
    public void Update(GameTime time)
    {
        Tick = time.Tick;
        Events.Tick = time.Tick;
        for (var i = 0; i < _systems.Count; i++)
        {
            _systems[i].Update(this, time);
        }

        Events.Deliver();
        Tick = time.Tick + 1;
        Events.Tick = Tick;
    }

    /// <summary>
    /// Delivers events published between ticks (e.g. by menus) when no tick will run soon, such as while the game
    /// is paused.
    /// </summary>
    public void DeliverEvents() => Events.Deliver();

    // Ids are appended in ascending order, so the list stays sorted and a binary search finds them.
    private int IndexOf(EntityId id)
    {
        int low = 0, high = _entities.Count - 1;
        while (low <= high)
        {
            var mid = low + ((high - low) / 2);
            var value = _entities[mid].Id.Value;
            if (value == id.Value)
            {
                return mid;
            }

            if (value < id.Value)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return -1;
    }
}
