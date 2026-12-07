using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// Host-independent game loop: turns frame timestamps into fixed simulation steps, feeds buffered
/// input to the <see cref="IGame"/>, and renders once per frame. Contains no browser-specific code.
/// </summary>
public sealed class GameLoop
{
    private readonly IGame _game;
    private readonly IGraphicsDevice _graphics;
    private readonly FixedTimestep _timestep;
    private readonly InputBuffer _input = new();
    private double? _lastTimestampMs;

    /// <summary>Creates a loop that drives <paramref name="game"/> and renders to <paramref name="graphics"/>.</summary>
    public GameLoop(IGame game, IGraphicsDevice graphics, FixedTimestep? timestep = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(graphics);
        _game = game;
        _graphics = graphics;
        _timestep = timestep ?? new FixedTimestep();
    }

    /// <summary>Number of simulation steps executed so far.</summary>
    public long Tick { get; private set; }

    /// <summary>Number of frames rendered so far.</summary>
    public long Frame { get; private set; }

    /// <summary>
    /// Whether frames advance the simulation. While false, no <see cref="IGame.Update"/> runs and the time
    /// that passes is discarded (so resuming does not catch up), but every frame is still rendered.
    /// </summary>
    public bool IsSimulating { get; set; } = true;

    /// <summary>
    /// Handles one display frame. <paramref name="timestampMs"/> is a monotonic timestamp in milliseconds
    /// (e.g. the <c>requestAnimationFrame</c> timestamp).
    /// </summary>
    public void OnFrame(double timestampMs)
    {
        var elapsedSeconds = _lastTimestampMs is { } last ? (timestampMs - last) / 1000.0 : 0;
        _lastTimestampMs = timestampMs;

        var steps = IsSimulating ? _timestep.Advance(elapsedSeconds) : 0;
        for (var i = 0; i < steps; i++)
        {
            _game.Update(new GameTime(Tick, _timestep.StepSeconds), _input.Consume());
            Tick++;
        }

        _game.Render(_graphics, _timestep.Alpha);
        Frame++;
    }

    /// <summary>Records a key event; <paramref name="code"/> is a <c>KeyboardEvent.code</c>.</summary>
    public void OnKey(string code, bool isDown)
    {
        if (isDown)
        {
            _input.KeyDown(code);
        }
        else
        {
            _input.KeyUp(code);
        }
    }

    /// <summary>Releases all held keys, e.g. when the page loses focus or a menu opens.</summary>
    public void ReleaseKeys() => _input.Clear();

    /// <summary>Captures diagnostic state for tests and debugging.</summary>
    public EngineSnapshot Snapshot()
    {
        var stats = _graphics.LastFrameStats;
        return new(
            Tick,
            Frame,
            _graphics.Width,
            _graphics.Height,
            [.. _input.Held.Order(StringComparer.Ordinal)],
            stats.DrawCalls,
            stats.Triangles);
    }
}
