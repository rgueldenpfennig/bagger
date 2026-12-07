namespace Bagger.Core.Diagnostics;

/// <summary>
/// Measures rendered frames per second from display-frame timestamps, averaged over a fixed window so
/// the readout is stable enough to read. Diagnostics only: it never influences the simulation.
/// </summary>
public sealed class FrameRateCounter
{
    private double? _windowStartMs;
    private int _framesInWindow;

    /// <param name="windowMs">Averaging window in milliseconds; the value updates once per window.</param>
    public FrameRateCounter(double windowMs = 500)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowMs);
        WindowMs = windowMs;
    }

    /// <summary>Averaging window in milliseconds.</summary>
    public double WindowMs { get; }

    /// <summary>Frames per second measured over the last complete window; 0 until the first window completes.</summary>
    public double FramesPerSecond { get; private set; }

    /// <summary>Records a frame at <paramref name="timestampMs"/>; returns true when <see cref="FramesPerSecond"/> was updated.</summary>
    public bool AddFrame(double timestampMs)
    {
        if (_windowStartMs is not { } start || timestampMs < start)
        {
            // First frame, or the clock went backwards: start a new window.
            _windowStartMs = timestampMs;
            _framesInWindow = 0;
            return false;
        }

        _framesInWindow++;
        var elapsed = timestampMs - start;
        if (elapsed < WindowMs)
        {
            return false;
        }

        FramesPerSecond = _framesInWindow * 1000.0 / elapsed;
        _windowStartMs = timestampMs;
        _framesInWindow = 0;
        return true;
    }
}
