using System.Diagnostics.CodeAnalysis;

namespace Bagger.Core.Hud;

/// <summary>
/// Decides when the host needs a new <see cref="HudModel"/>: only when a shown value changed. Gauges that change
/// continuously (speed, fill) are passed on at most every <see cref="GaugeIntervalMs"/>, so the readout stays calm
/// and screen readers announce it at a throttled rate; everything else (visibility, tool, camera) immediately. A
/// held-back gauge value is passed on once the interval has passed, so the last value always arrives.
/// </summary>
public sealed class HudPresenter
{
    /// <summary>Minimum time between two updates that only change gauges, in milliseconds.</summary>
    public const double GaugeIntervalMs = 250;

    private HudModel? _last;
    private double _lastUpdateMs;

    /// <summary>
    /// Returns true and <paramref name="current"/> when the host should show it, i.e. it differs from the last model
    /// returned (and, for gauge-only changes, the interval has passed); false when nothing needs to be pushed.
    /// </summary>
    /// <param name="current">What the HUD should show now.</param>
    /// <param name="timestampMs">The current frame's timestamp in milliseconds.</param>
    /// <param name="update">The model to show, or null.</param>
    public bool TryTakeUpdate(HudModel current, double timestampMs, [NotNullWhen(true)] out HudModel? update)
    {
        ArgumentNullException.ThrowIfNull(current);
        update = null;
        if (current == _last)
        {
            return false;
        }

        var onlyGauges = _last is not null && current == _last with { Fill = current.Fill, Speed = current.Speed };
        if (onlyGauges && timestampMs - _lastUpdateMs < GaugeIntervalMs)
        {
            return false;
        }

        _last = current;
        _lastUpdateMs = timestampMs;
        update = current;
        return true;
    }
}
