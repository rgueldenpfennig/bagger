using Bagger.Core.Audio;

namespace Bagger.Core.Diagnostics;

/// <summary>The sound output as seen by browser tests.</summary>
/// <param name="State">Whether sound can play.</param>
/// <param name="OneShotsPlayed">One-shots sent to the device so far.</param>
/// <param name="OutputLevel">RMS level of the master output at the last frame; 0 while silent or not running.</param>
/// <param name="MasterVolume">Master volume in percent (see <see cref="AudioVolume.Master"/>).</param>
/// <param name="EffectsVolume">Effects volume in percent (see <see cref="AudioVolume.Effects"/>).</param>
/// <param name="Muted">Whether sound is off (see <see cref="AudioVolume.Muted"/>).</param>
/// <param name="MasterGain">The resulting linear gain of the master output; 0 while muted (see <see cref="AudioVolume.MasterGain"/>).</param>
public sealed record AudioSnapshot(
    AudioState State,
    long OneShotsPlayed,
    double OutputLevel,
    int MasterVolume,
    int EffectsVolume,
    bool Muted,
    double MasterGain)
{
    /// <summary>The snapshot of a game without sound, at the default volume.</summary>
    public static AudioSnapshot Unavailable { get; } = new(
        AudioState.Unavailable,
        0,
        0,
        AudioVolume.Default.Master,
        AudioVolume.Default.Effects,
        AudioVolume.Default.Muted,
        AudioVolume.Default.MasterGain);
}
