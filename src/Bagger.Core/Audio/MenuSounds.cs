using Bagger.Core.Ui;

namespace Bagger.Core.Audio;

/// <summary>
/// The sound of the menus: a short click when an item is confirmed, whatever the input (Enter or Space, a click or a
/// tap; see <see cref="ScreenFeedback.Confirmed"/>). Moving the focus (arrow keys, Tab, mouse hover), changing an
/// option with Left/Right and going back are silent. Changing a volume in the settings plays the same click as a preview
/// at the new level (see <see cref="GameShell"/>).
/// </summary>
public static class MenuSounds
{
    /// <summary>Clip id of the click.</summary>
    public const int ClickClipId = 1;

    // MenuSounds.cs
    /// <summary>A bright, very short click with a slightly falling pitch.</summary>
    public static SynthParameters Click { get; } = new(Waveform.Triangle, 1_800, 1_700, new Envelope(0.001f, 0.004f, 0.03f), Noise: 0.05f, Gain: 0.1f, Seed: 1);

    /// <summary>Builds the menu clips.</summary>
    public static IReadOnlyList<SoundClip> CreateClips(int sampleRate = SoundClip.DefaultSampleRate) =>
    [
        SoundSynth.CreateClip(ClickClipId, Click, sampleRate),
    ];

    /// <summary>The clip that a navigation plays, or null when it is silent.</summary>
    public static int? ClipFor(ScreenFeedback feedback) => feedback == ScreenFeedback.Confirmed ? ClickClipId : null;
}
