using Bagger.Core.Audio;

namespace Bagger.Core.Diagnostics;

/// <summary>The sound output as seen by browser tests.</summary>
/// <param name="State">Whether sound can play.</param>
/// <param name="OneShotsPlayed">One-shots sent to the device so far.</param>
/// <param name="OutputLevel">RMS level of the master output at the last frame; 0 while silent or not running.</param>
public sealed record AudioSnapshot(AudioState State, long OneShotsPlayed, double OutputLevel)
{
    /// <summary>The snapshot of a game without sound.</summary>
    public static AudioSnapshot Unavailable { get; } = new(AudioState.Unavailable, 0, 0);
}
