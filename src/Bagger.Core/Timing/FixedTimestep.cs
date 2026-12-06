namespace Bagger.Core.Timing;

/// <summary>
/// Converts variable wall-clock frame times into a whole number of fixed simulation steps,
/// so the simulation is deterministic regardless of the display refresh rate.
/// </summary>
public sealed class FixedTimestep
{
    /// <summary>Default simulation rate in steps per second.</summary>
    public const int DefaultStepsPerSecond = 60;

    // Tolerance for floating-point error, e.g. 0.3 / 0.1 = 2.9999999999999996 must count as 3 steps.
    private const double Epsilon = 1e-9;

    private double _accumulator;

    /// <param name="stepSeconds">Duration of one simulation step.</param>
    /// <param name="maxFrameSeconds">
    /// Upper bound for a single frame's elapsed time. Longer frames (background tab, debugger pause)
    /// are clamped so the simulation never tries to catch up with hundreds of steps at once.
    /// </param>
    public FixedTimestep(double stepSeconds = 1.0 / DefaultStepsPerSecond, double maxFrameSeconds = 0.25)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepSeconds);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFrameSeconds, stepSeconds);
        StepSeconds = stepSeconds;
        MaxFrameSeconds = maxFrameSeconds;
    }

    /// <summary>Duration of one simulation step in seconds.</summary>
    public double StepSeconds { get; }

    /// <summary>Maximum elapsed time accepted for a single frame.</summary>
    public double MaxFrameSeconds { get; }

    /// <summary>Fraction (0..1) of a step left over; use it to interpolate rendering between steps.</summary>
    public double Alpha => _accumulator / StepSeconds;

    /// <summary>Adds elapsed frame time and returns how many simulation steps must run now.</summary>
    public int Advance(double elapsedSeconds)
    {
        if (double.IsNaN(elapsedSeconds) || elapsedSeconds <= 0)
        {
            return 0;
        }

        _accumulator += Math.Min(elapsedSeconds, MaxFrameSeconds);
        var steps = (int)((_accumulator / StepSeconds) + Epsilon);
        _accumulator = Math.Max(0, _accumulator - (steps * StepSeconds));
        return steps;
    }
}
