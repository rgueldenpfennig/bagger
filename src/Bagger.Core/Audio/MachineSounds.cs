using Bagger.Core.Excavators;

namespace Bagger.Core.Audio;

/// <summary>
/// The clips of the excavator (played by <see cref="MachineAudio"/>): looped engine, hydraulics, relief, track and tyre
/// sounds, and the one-shot clunk of a tool change. Each loop is one second long with whole numbers of oscillator
/// periods and pulses, so it loops without a click; its pitch and gain are set while it plays.
/// </summary>
public static class MachineSounds
{
    /// <summary>Clip id of the engine loop.</summary>
    public const int EngineClipId = 2;

    /// <summary>Clip id of the hydraulics whine.</summary>
    public const int HydraulicsClipId = 3;

    /// <summary>Clip id of the relief tone.</summary>
    public const int ReliefClipId = 4;

    /// <summary>Clip id of the track clatter.</summary>
    public const int TracksClipId = 5;

    /// <summary>Clip id of the tyre noise.</summary>
    public const int TyresClipId = 6;

    /// <summary>Clip id of the tool change clunk.</summary>
    public const int ToolClunkClipId = 7;

    // MachineSounds.cs
    /// <summary>A diesel's deep, muffled hum with a soft beat (loop).</summary>
    public static SynthParameters Engine { get; } = new(Waveform.Triangle, 36, 36, new Envelope(0f, 1f, 0f), Noise: 0.45f, Gain: 1f, Seed: 2, Pulse: 18f, PulseDepth: 0.3f, LowPass: 180f);

    /// <summary>The hydraulic pumps' whine (loop).</summary>
    public static SynthParameters Hydraulics { get; } = new(Waveform.Triangle, 420, 420, new Envelope(0f, 1f, 0f), Noise: 0.2f, Gain: 0.3f, Seed: 3);

    /// <summary>A strained, buzzing tone: oil forced over the relief valve (loop).</summary>
    public static SynthParameters Relief { get; } = new(Waveform.Sawtooth, 610, 610, new Envelope(0f, 1f, 0f), Noise: 0.35f, Gain: 0.25f, Seed: 4, Pulse: 30f, PulseDepth: 0.3f);

    /// <summary>The rhythmic clatter of track shoes (loop).</summary>
    public static SynthParameters Tracks { get; } = new(Waveform.Square, 90, 90, new Envelope(0f, 1f, 0f), Noise: 0.7f, Gain: 0.5f, Seed: 5, Pulse: 6f, PulseDepth: 0.9f);

    /// <summary>Tyres rolling over the ground: a low hum with noise (loop).</summary>
    public static SynthParameters Tyres { get; } = new(Waveform.Sine, 70, 70, new Envelope(0f, 1f, 0f), Noise: 0.5f, Gain: 0.4f, Seed: 6, Pulse: 3f, PulseDepth: 0.25f);

    /// <summary>The dull metal clunk of the quick coupler locking a new tool.</summary>
    public static SynthParameters ToolClunk { get; } = new(Waveform.Square, 160, 80, new Envelope(0.002f, 0.02f, 0.15f), Noise: 0.4f, Gain: 0.45f, Seed: 7);

    /// <summary>The ids of the looped clips.</summary>
    public static IReadOnlyList<int> LoopClipIds { get; } = [EngineClipId, HydraulicsClipId, ReliefClipId, TracksClipId, TyresClipId];

    /// <summary>Builds the machine's clips.</summary>
    public static IReadOnlyList<SoundClip> CreateClips(int sampleRate = SoundClip.DefaultSampleRate) =>
    [
        SoundSynth.CreateClip(EngineClipId, Engine, sampleRate),
        SoundSynth.CreateClip(HydraulicsClipId, Hydraulics, sampleRate),
        SoundSynth.CreateClip(ReliefClipId, Relief, sampleRate),
        SoundSynth.CreateClip(TracksClipId, Tracks, sampleRate),
        SoundSynth.CreateClip(TyresClipId, Tyres, sampleRate),
        SoundSynth.CreateClip(ToolClunkClipId, ToolClunk, sampleRate),
    ];

    /// <summary>The travel clip of <paramref name="undercarriage"/>: tracks clatter, tyres roll.</summary>
    public static int TravelClipFor(Undercarriage undercarriage) => undercarriage switch
    {
        TrackedUndercarriage => TracksClipId,
        WheeledUndercarriage => TyresClipId,
        _ => throw new ArgumentException($"Unknown undercarriage type {undercarriage?.GetType().Name}.", nameof(undercarriage)),
    };
}
