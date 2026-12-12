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
    /// <summary>
    /// The looped voices of the last frame that reached the device, e.g. the engine; empty while the device cannot play.
    /// </summary>
    public IReadOnlyList<VoiceSnapshot> Voices { get; init; } = Array.Empty<VoiceSnapshot>();

    /// <summary>
    /// The engine's load in [0, 1] (0 = idle, 1 = full), which its pitch and gain follow; it moves towards the demand of
    /// the controls at a limited rate. Reported also while the device cannot play; 0 without an excavator.
    /// </summary>
    public double EngineLoad { get; init; }

    /// <summary>Equal when every value is, comparing the <see cref="Voices"/> element by element.</summary>
    public bool Equals(AudioSnapshot? other) =>
        other is not null
        && State == other.State
        && OneShotsPlayed == other.OneShotsPlayed
        && OutputLevel.Equals(other.OutputLevel)
        && MasterVolume == other.MasterVolume
        && EffectsVolume == other.EffectsVolume
        && Muted == other.Muted
        && MasterGain.Equals(other.MasterGain)
        && EngineLoad.Equals(other.EngineLoad)
        && Voices.SequenceEqual(other.Voices);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(State, OneShotsPlayed, OutputLevel, MasterVolume, EffectsVolume, Muted, MasterGain, EngineLoad);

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

/// <summary>A looped voice as the last frame played it.</summary>
/// <param name="Id">Which voice, e.g. <c>"engine"</c> (see <see cref="MachineAudio"/>).</param>
/// <param name="Gain">Its linear gain, before the effects and master gains.</param>
/// <param name="Rate">Its playback rate (1 = as synthesized).</param>
public sealed record VoiceSnapshot(string Id, double Gain, double Rate);
