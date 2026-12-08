namespace Bagger.Core.Audio;

/// <summary>The basic shape of an oscillator in <see cref="SoundSynth"/>.</summary>
public enum Waveform
{
    /// <summary>A pure tone.</summary>
    Sine,

    /// <summary>A hollow, buzzy tone (odd harmonics only).</summary>
    Square,

    /// <summary>A soft tone between sine and square.</summary>
    Triangle,

    /// <summary>A bright, buzzy tone (all harmonics).</summary>
    Sawtooth,

    /// <summary>White noise, no pitch.</summary>
    Noise,
}

/// <summary>
/// The loudness of a sound over time: a linear rise over <see cref="Attack"/>, full level for <see cref="Hold"/>,
/// then a quadratic fall to silence over <see cref="Release"/>, which sounds like a natural decay. All in seconds.
/// </summary>
/// <param name="Attack">Rise time from silence to full level.</param>
/// <param name="Hold">Time at full level.</param>
/// <param name="Release">Fall time from full level to silence.</param>
public readonly record struct Envelope(float Attack, float Hold, float Release)
{
    /// <summary>Length of the whole sound in seconds.</summary>
    public float Duration => Attack + Hold + Release;

    /// <summary>The level in [0, 1] at <paramref name="time"/> seconds after the start.</summary>
    public float LevelAt(float time)
    {
        if (time < 0 || time >= Duration)
        {
            return 0;
        }

        if (time < Attack)
        {
            return time / Attack;
        }

        if (time < Attack + Hold)
        {
            return 1;
        }

        var remaining = 1 - ((time - Attack - Hold) / Release);
        return remaining * remaining;
    }
}

/// <summary>
/// What <see cref="SoundSynth"/> builds: one oscillator whose pitch glides (exponentially, as the ear hears it)
/// from <see cref="Frequency"/> to <see cref="EndFrequency"/>, mixed with seeded white noise and shaped by an
/// <see cref="Envelope"/>.
/// </summary>
/// <param name="Waveform">The oscillator's shape.</param>
/// <param name="Frequency">Pitch at the start in Hz.</param>
/// <param name="EndFrequency">Pitch at the end in Hz (equal to <paramref name="Frequency"/> for a steady tone).</param>
/// <param name="Envelope">Loudness over time; its duration is the clip's length.</param>
/// <param name="Noise">Share of white noise in [0, 1] (0 = pure oscillator, 1 = noise only).</param>
/// <param name="Gain">Peak level in [0, 1].</param>
/// <param name="Seed">Seeds the noise, so the same parameters always give the same samples.</param>
public sealed record SynthParameters(
    Waveform Waveform,
    float Frequency,
    float EndFrequency,
    Envelope Envelope,
    float Noise = 0,
    float Gain = 1,
    uint Seed = 1);

/// <summary>
/// Builds sound clips procedurally from <see cref="SynthParameters"/>, like <see cref="Graphics.MeshBuilder"/>
/// builds meshes. Pure and deterministic: no browser APIs, no unseeded randomness, so the same parameters always
/// give exactly the same samples.
/// </summary>
public static class SoundSynth
{
    /// <summary>Renders <paramref name="parameters"/> into a clip with id <paramref name="id"/>.</summary>
    public static SoundClip CreateClip(int id, SynthParameters parameters, int sampleRate = SoundClip.DefaultSampleRate) =>
        new(id, sampleRate, Render(parameters, sampleRate));

    /// <summary>
    /// Renders <paramref name="parameters"/> into mono samples in [−1, 1]: <c>ceil(duration × sampleRate)</c>
    /// samples, at least one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range, e.g. a negative envelope time.</exception>
    public static float[] Render(SynthParameters parameters, int sampleRate = SoundClip.DefaultSampleRate)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8_000);
        Validate(parameters);

        var envelope = parameters.Envelope;
        var duration = envelope.Duration;
        var samples = new float[Math.Max(1, (int)Math.Ceiling(duration * sampleRate))];
        var glide = Math.Log(parameters.EndFrequency / parameters.Frequency);
        var noise = parameters.Waveform == Waveform.Noise ? 1f : parameters.Noise;
        var random = parameters.Seed;
        var phase = 0.0;
        for (var i = 0; i < samples.Length; i++)
        {
            var time = (float)i / sampleRate;
            var tone = Oscillator(parameters.Waveform, phase);
            var white = NextNoise(ref random);
            var value = (((1 - noise) * tone) + (noise * white)) * envelope.LevelAt(time) * parameters.Gain;
            samples[i] = Math.Clamp(value, -1f, 1f);

            var frequency = parameters.Frequency * Math.Exp(glide * time / duration);
            phase += frequency / sampleRate;
            phase -= Math.Floor(phase);
        }

        return samples;
    }

    private static void Validate(SynthParameters parameters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parameters.Frequency, nameof(parameters));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parameters.EndFrequency, nameof(parameters));
        var envelope = parameters.Envelope;
        ArgumentOutOfRangeException.ThrowIfNegative(envelope.Attack, nameof(parameters));
        ArgumentOutOfRangeException.ThrowIfNegative(envelope.Hold, nameof(parameters));
        ArgumentOutOfRangeException.ThrowIfNegative(envelope.Release, nameof(parameters));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(envelope.Duration, nameof(parameters));
        if (parameters.Noise is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.Noise, "Noise must be in [0, 1].");
        }

        if (parameters.Gain is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.Gain, "Gain must be in [0, 1].");
        }
    }

    // One period per phase unit [0, 1), each shape in [−1, 1].
    private static float Oscillator(Waveform waveform, double phase) => waveform switch
    {
        Waveform.Sine => (float)Math.Sin(2 * Math.PI * phase),
        Waveform.Square => phase < 0.5 ? 1f : -1f,
        Waveform.Triangle => (float)(1 - (4 * Math.Abs(phase - 0.5))),
        Waveform.Sawtooth => (float)((2 * phase) - 1),
        _ => 0f,
    };

    // A 32-bit linear congruential generator (Numerical Recipes constants): tiny, seedable, and accepts any seed.
    private static float NextNoise(ref uint state)
    {
        state = unchecked((state * 1_664_525u) + 1_013_904_223u);
        return ((state >> 8) / (float)(1 << 23)) - 1f;
    }
}
