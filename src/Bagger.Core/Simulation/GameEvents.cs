namespace Bagger.Core.Simulation;

/// <summary>
/// Marks a game event type. Events are small immutable structs (e.g. <c>readonly record struct</c>) so that
/// publishing one never allocates.
/// </summary>
public interface IGameEvent;

/// <summary>Receives events of type <typeparamref name="T"/> from <see cref="GameEvents"/>.</summary>
public delegate void GameEventListener<T>(in T gameEvent)
    where T : struct, IGameEvent;

/// <summary>A delivered event as browser tests see it: the tick it was published in and its type name.</summary>
/// <param name="Tick">The tick the event was published in (between ticks: the next tick).</param>
/// <param name="Type">The event's type name, e.g. <c>"MachineSpawned"</c>.</param>
public readonly record struct EventRecord(long Tick, string Type);

/// <summary>
/// The game-event queue of a <see cref="World"/>. Systems (and the shell, between ticks) publish typed event
/// structs into the queue; <see cref="Deliver"/>, called by the world at the end of every tick, hands them to the
/// subscribers in publish order, so every system sees the same settled tick state. Events published while
/// delivering wait for the next delivery. The last <see cref="RecentCapacity"/> delivered events are kept for tests.
/// </summary>
/// <remarks>
/// Each event type has its own reusable buffer and the queue only records (buffer, slot) pairs, so once the buffers
/// have grown, publishing and delivering allocate nothing. Two sets of buffers alternate: one collects, the other
/// is being delivered.
/// </remarks>
public sealed class GameEvents
{
    /// <summary>How many delivered events <see cref="GetRecent"/> keeps by default.</summary>
    public const int DefaultRecentCapacity = 32;

    private static int _typeCount;

    private readonly List<QueuedEvent>[] _queues = [[], []];
    private readonly EventRecord[] _recent;
    private Channel?[] _channels = [];
    private int _collecting;
    private int _recentStart;
    private int _recentCount;

    /// <summary>Creates an empty queue that keeps the last <paramref name="recentCapacity"/> delivered events.</summary>
    public GameEvents(int recentCapacity = DefaultRecentCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(recentCapacity);
        _recent = new EventRecord[recentCapacity];
    }

    /// <summary>The tick new events are stamped with; their <see cref="World"/> keeps it current.</summary>
    public long Tick { get; internal set; }

    /// <summary>Events published and not delivered yet.</summary>
    public int PendingCount => _queues[_collecting].Count;

    /// <summary>How many delivered events <see cref="GetRecent"/> keeps.</summary>
    public int RecentCapacity => _recent.Length;

    /// <summary>Queues <paramref name="gameEvent"/> for the next <see cref="Deliver"/>.</summary>
    public void Publish<T>(in T gameEvent)
        where T : struct, IGameEvent
    {
        var channel = GetChannel<T>();
        var slot = channel.Add(_collecting, gameEvent);
        _queues[_collecting].Add(new QueuedEvent(channel, slot, Tick));
    }

    /// <summary>Calls <paramref name="handler"/> for every delivered event of type <typeparamref name="T"/>.</summary>
    public void Subscribe<T>(GameEventListener<T> handler)
        where T : struct, IGameEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        GetChannel<T>().Handlers.Add(handler);
    }

    /// <summary>Stops calling <paramref name="handler"/>; returns false if it was not subscribed.</summary>
    public bool Unsubscribe<T>(GameEventListener<T> handler)
        where T : struct, IGameEvent => GetChannel<T>().Handlers.Remove(handler);

    /// <summary>
    /// Hands every queued event to its subscribers in publish order and records it in <see cref="GetRecent"/>.
    /// Events published by a subscriber meanwhile stay queued for the next call.
    /// </summary>
    public void Deliver()
    {
        var delivering = _collecting;
        _collecting = 1 - delivering;
        var queue = _queues[delivering];
        foreach (var queued in queue)
        {
            Record(new EventRecord(queued.Tick, queued.Channel.TypeName));
            queued.Channel.Deliver(delivering, queued.Slot);
        }

        queue.Clear();
        foreach (var channel in _channels)
        {
            channel?.Clear(delivering);
        }
    }

    /// <summary>The last delivered events (at most <see cref="RecentCapacity"/>), oldest first.</summary>
    public EventRecord[] GetRecent()
    {
        var result = new EventRecord[_recentCount];
        for (var i = 0; i < _recentCount; i++)
        {
            result[i] = _recent[(_recentStart + i) % _recent.Length];
        }

        return result;
    }

    private void Record(EventRecord record)
    {
        if (_recentCount < _recent.Length)
        {
            _recent[(_recentStart + _recentCount++) % _recent.Length] = record;
            return;
        }

        _recent[_recentStart] = record;
        _recentStart = (_recentStart + 1) % _recent.Length;
    }

    private Channel<T> GetChannel<T>()
        where T : struct, IGameEvent
    {
        var index = TypeIndex<T>.Value;
        if (index >= _channels.Length)
        {
            Array.Resize(ref _channels, Math.Max(index + 1, _channels.Length * 2));
        }

        return (Channel<T>)(_channels[index] ??= new Channel<T>());
    }

    // A process-wide index per event type, only used to find its channel; delivery order never depends on it.
    private static class TypeIndex<T>
    {
        public static readonly int Value = Interlocked.Increment(ref _typeCount) - 1;
    }

    private readonly record struct QueuedEvent(Channel Channel, int Slot, long Tick);

    private abstract class Channel
    {
        public abstract string TypeName { get; }

        public abstract void Deliver(int buffer, int slot);

        public abstract void Clear(int buffer);
    }

    private sealed class Channel<T> : Channel
        where T : struct, IGameEvent
    {
        private readonly List<T>[] _buffers = [[], []];

        public List<GameEventListener<T>> Handlers { get; } = [];

        public override string TypeName { get; } = typeof(T).Name;

        public int Add(int buffer, in T gameEvent)
        {
            var events = _buffers[buffer];
            events.Add(gameEvent);
            return events.Count - 1;
        }

        // Handlers added or removed by a handler take effect from the next event on.
        public override void Deliver(int buffer, int slot)
        {
            var gameEvent = _buffers[buffer][slot];
            for (var i = 0; i < Handlers.Count; i++)
            {
                Handlers[i](gameEvent);
            }
        }

        public override void Clear(int buffer) => _buffers[buffer].Clear();
    }
}
