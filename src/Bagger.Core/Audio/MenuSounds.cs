using Bagger.Core.Ui;

namespace Bagger.Core.Audio;

/// <summary>
/// The sounds of screen navigation: a short tick when the focus or an option moves, a click on Confirm and a lower
/// click on Back. They follow <see cref="ScreenFeedback"/> (see <see cref="ScreenStack.Feedback"/>), so every input
/// device that navigates screens gets them: keys, clicks and taps, the mouse moving onto an item.
/// </summary>
public static class MenuSounds
{
    /// <summary>Clip id of the focus tick.</summary>
    public const int TickClipId = 1;

    /// <summary>Clip id of the Confirm click.</summary>
    public const int ClickClipId = 2;

    /// <summary>Clip id of the Back click (lower than <see cref="ClickClipId"/>).</summary>
    public const int BackClipId = 3;

    /// <summary>A bright, very short blip.</summary>
    public static SynthParameters Tick { get; } = new(Waveform.Triangle, 2_200, 1_700, new Envelope(0.001f, 0.004f, 0.03f), Noise: 0.05f, Gain: 0.35f, Seed: 1);

    /// <summary>A short click with a falling pitch and a little noise for the "mechanical" edge.</summary>
    public static SynthParameters Click { get; } = new(Waveform.Square, 1_100, 650, new Envelope(0.001f, 0.006f, 0.045f), Noise: 0.25f, Gain: 0.3f, Seed: 2);

    /// <summary>The same click about an octave lower.</summary>
    public static SynthParameters BackClick { get; } = Click with { Frequency = 550, EndFrequency = 320, Seed = 3 };

    /// <summary>Builds the three menu clips.</summary>
    public static IReadOnlyList<SoundClip> CreateClips(int sampleRate = SoundClip.DefaultSampleRate) =>
    [
        SoundSynth.CreateClip(TickClipId, Tick, sampleRate),
        SoundSynth.CreateClip(ClickClipId, Click, sampleRate),
        SoundSynth.CreateClip(BackClipId, BackClick, sampleRate),
    ];

    /// <summary>The clip that a navigation plays.</summary>
    public static int ClipFor(ScreenFeedback feedback) => feedback switch
    {
        ScreenFeedback.Confirmed => ClickClipId,
        ScreenFeedback.Back => BackClipId,
        _ => TickClipId,
    };
}
