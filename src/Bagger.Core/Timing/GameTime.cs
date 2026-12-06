namespace Bagger.Core.Timing;

/// <summary>Timing information for one fixed simulation step.</summary>
/// <param name="Tick">Zero-based index of this step.</param>
/// <param name="StepSeconds">Fixed duration of a step in seconds.</param>
public readonly record struct GameTime(long Tick, double StepSeconds)
{
    /// <summary>Total simulated time at the start of this step.</summary>
    public double TotalSeconds => Tick * StepSeconds;
}
