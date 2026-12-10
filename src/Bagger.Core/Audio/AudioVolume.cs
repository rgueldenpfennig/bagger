namespace Bagger.Core.Audio;

/// <summary>
/// The player's volume settings: master and effects volume in percent (0–100 in <see cref="StepPercent"/> steps) and
/// whether sound is muted. Muting silences everything through <see cref="MasterGain"/> but keeps both percentages, so
/// turning the sound back on restores them. The percentages are slider positions; <see cref="Gain"/> maps them to
/// linear gain on a perceptual curve.
/// </summary>
public readonly record struct AudioVolume
{
    /// <summary>Size of one volume step, in percent.</summary>
    public const int StepPercent = 10;

    /// <summary>The highest volume, in percent.</summary>
    public const int MaxPercent = 100;

    /// <summary>Master volume on a first visit, in percent.</summary>
    public const int DefaultMasterPercent = 80;

    /// <summary>Effects volume on a first visit, in percent.</summary>
    public const int DefaultEffectsPercent = 100;

    private readonly int _master;
    private readonly int _effects;

    /// <param name="master">Master volume in percent; normalized with <see cref="Normalize"/>.</param>
    /// <param name="effects">Effects volume in percent; normalized with <see cref="Normalize"/>.</param>
    /// <param name="muted">Whether all sound is off.</param>
    public AudioVolume(int master, int effects, bool muted = false)
    {
        Master = master;
        Effects = effects;
        Muted = muted;
    }

    /// <summary>The volume of a first visit: master 80 %, effects 100 %, sound on.</summary>
    public static AudioVolume Default { get; } = new(DefaultMasterPercent, DefaultEffectsPercent);

    /// <summary>Master volume in percent, a multiple of <see cref="StepPercent"/> in [0, 100]; applies to every sound.</summary>
    public int Master { get => _master; init => _master = Normalize(value); }

    /// <summary>Effects volume in percent, a multiple of <see cref="StepPercent"/> in [0, 100]; applies to sound effects.</summary>
    public int Effects { get => _effects; init => _effects = Normalize(value); }

    /// <summary>Whether all sound is off; the percentages are kept.</summary>
    public bool Muted { get; init; }

    /// <summary>Linear gain of the master output: 0 while muted, else <see cref="Gain"/> of <see cref="Master"/>.</summary>
    public double MasterGain => Muted ? 0 : Gain(Master);

    /// <summary>Linear gain of the effects bus (before the master): <see cref="Gain"/> of <see cref="Effects"/>.</summary>
    public double EffectsGain => Gain(Effects);

    /// <summary>
    /// Clamps <paramref name="percent"/> to [0, <see cref="MaxPercent"/>] and rounds it to the nearest
    /// <see cref="StepPercent"/> (halves away from zero), so stored or stepped values always land on a step.
    /// </summary>
    public static int Normalize(int percent)
    {
        var clamped = Math.Clamp(percent, 0, MaxPercent);
        return (clamped + (StepPercent / 2)) / StepPercent * StepPercent;
    }

    /// <summary>
    /// Linear gain of a slider position: the square of the fraction, so loudness follows the slider roughly as the
    /// ear hears it (50 % is −12 dB, clearly about half as loud) instead of staying near full until the very end.
    /// </summary>
    public static double Gain(int percent)
    {
        // Squared in integers, divided once: 80 % gives exactly the double nearest 0.64 (shown as "0.64").
        var step = Normalize(percent);
        return step * step / (double)(MaxPercent * MaxPercent);
    }
}
