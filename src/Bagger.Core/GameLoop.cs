using Bagger.Core.Diagnostics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// Host-independent game loop: turns frame timestamps into fixed simulation steps, feeds buffered
/// input to the <see cref="IGame"/>, and renders once per frame. Contains no browser-specific code.
/// Each step's input is one <see cref="ActionFrame"/>: the keyboard (read through the <see cref="KeyMap"/>) merged
/// with the frame of the other devices (see <see cref="SetActions"/>).
/// </summary>
public sealed class GameLoop
{
    private readonly IGame _game;
    private readonly IGraphicsDevice _graphics;
    private readonly FixedTimestep _timestep;
    private readonly InputBuffer _input = new();
    private readonly KeyMap _keyMap;
    private ActionFrame _actions;
    private ActionSet _pendingPressed;
    private double? _lastTimestampMs;

    /// <summary>Creates a loop that drives <paramref name="game"/> and renders to <paramref name="graphics"/>.</summary>
    /// <param name="game">The game to drive.</param>
    /// <param name="graphics">Where the game renders.</param>
    /// <param name="timestep">Simulation step; defaults to 60 Hz.</param>
    /// <param name="keyMap">How keys become actions; defaults to <see cref="KeyMap.Default"/>.</param>
    public GameLoop(IGame game, IGraphicsDevice graphics, FixedTimestep? timestep = null, KeyMap? keyMap = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(graphics);
        _game = game;
        _graphics = graphics;
        _timestep = timestep ?? new FixedTimestep();
        _keyMap = keyMap ?? KeyMap.Default;
    }

    /// <summary>Number of simulation steps executed so far.</summary>
    public long Tick { get; private set; }

    /// <summary>Number of frames rendered so far.</summary>
    public long Frame { get; private set; }

    /// <summary>
    /// The fraction (0..1) of the next step already elapsed at the last frame, as passed to <see cref="IGame.Render"/>;
    /// sound interpolates with it too.
    /// </summary>
    public double Alpha => _timestep.Alpha;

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
            var actions = ActionFrame.Merge(_keyMap.Read(_input.Consume()), _actions with { Pressed = _pendingPressed });
            _pendingPressed = ActionSet.Empty;
            _game.Update(new GameTime(Tick, _timestep.StepSeconds), actions);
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

    /// <summary>
    /// Sets the actions of the devices other than the keyboard (the gamepad), read once per frame: its axes and held
    /// actions apply to every following step until the next call, its pressed actions to the next step only (even
    /// when a frame runs no step).
    /// </summary>
    public void SetActions(in ActionFrame actions)
    {
        _actions = actions with { Pressed = ActionSet.Empty };
        _pendingPressed |= actions.Pressed;
    }

    /// <summary>Releases all held keys and other devices' actions, e.g. when the page loses focus or a menu opens.</summary>
    public void ReleaseKeys()
    {
        _input.Clear();
        _actions = ActionFrame.None;
        _pendingPressed = ActionSet.Empty;
    }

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
