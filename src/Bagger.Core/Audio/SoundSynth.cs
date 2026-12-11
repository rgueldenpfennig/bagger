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
/// from <see cref="Frequency"/> to <see cref="EndFrequency"/>, mixed with seeded white noise, optionally darkened by a
/// low-pass filter (<see cref="LowPass"/>), shaped by an <see cref="Envelope"/> and optionally pulsed in loudness <see cref="Pulse"/> times a second (the chug of an engine,
/// the clatter of tracks).
/// </summary>
/// <remarks>
/// A clip meant to loop (see <see cref="AudioBatch.AddLoop"/>) loops without a click when it has no attack, release or
/// glide and whole numbers of oscillator periods and pulses fit into its length. The filter wraps around the clip's end, so
/// it keeps such a loop seamless.
/// </remarks>
/// <param name="Waveform">The oscillator's shape.</param>
/// <param name="Frequency">Pitch at the start in Hz.</param>
/// <param name="EndFrequency">Pitch at the end in Hz (equal to <paramref name="Frequency"/> for a steady tone).</param>
/// <param name="Envelope">Loudness over time; its duration is the clip's length.</param>
/// <param name="Noise">Share of white noise in [0, 1] (0 = pure oscillator, 1 = noise only).</param>
/// <param name="Gain">Peak level in [0, 1].</param>
/// <param name="Seed">Seeds the noise, so the same parameters always give the same samples.</param>
/// <param name="Pulse">Loudness pulses per second (0 = none); each pulse is a short peak, so it sounds like a beat.</param>
/// <param name="PulseDepth">How far the level drops between two pulses, in [0, 1] (0 = steady, 1 = to silence).</param>
/// <param name="LowPass">
/// Cutoff in Hz of a low-pass filter on the oscillator and noise (0 = none): it softens a bright waveform and turns hiss
/// into rumble. Two one-pole stages, so frequencies above the cutoff fall by 12 dB per octave.
/// </param>
public sealed record SynthParameters(
    Waveform Waveform,
    float Frequency,
    float EndFrequency,
    Envelope Envelope,
    float Noise = 0,
    float Gain = 1,
    uint Seed = 1,
    float Pulse = 0,
    float PulseDepth = 0,
    float LowPass = 0);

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
            samples[i] = ((1 - noise) * tone) + (noise * white);

            var frequency = parameters.Frequency * Math.Exp(glide * time / duration);
            phase += frequency / sampleRate;
            phase -= Math.Floor(phase);
        }

        if (parameters.LowPass > 0)
        {
            LowPass(samples, parameters.LowPass, sampleRate);
        }

        for (var i = 0; i < samples.Length; i++)
        {
            var time = (float)i / sampleRate;
            var level = envelope.LevelAt(time) * PulseLevel(parameters, time);
            samples[i] = Math.Clamp(samples[i] * level * parameters.Gain, -1f, 1f);
        }

        return samples;
    }

    // Two one-pole low-pass stages. The first pass only runs the filter over the clip to find its state at the end; the
    // second starts from that state, as if the clip had just played before, so a loop has no step at its seam. A one-shot
    // starts and ends near silence, where the state is close to zero anyway.
    private static void LowPass(float[] samples, float cutoff, int sampleRate)
    {
        var a = (float)(1 - Math.Exp(-2 * Math.PI * cutoff / sampleRate));
        var first = 0f;
        var second = 0f;
        foreach (var sample in samples)
        {
            first += a * (sample - first);
            second += a * (first - second);
        }

        for (var i = 0; i < samples.Length; i++)
        {
            first += a * (samples[i] - first);
            second += a * (first - second);
            samples[i] = second;
        }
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

        ArgumentOutOfRangeException.ThrowIfNegative(parameters.Pulse, nameof(parameters));
        ArgumentOutOfRangeException.ThrowIfNegative(parameters.LowPass, nameof(parameters));
        if (parameters.PulseDepth is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.PulseDepth, "PulseDepth must be in [0, 1].");
        }
    }

    // 1 at the top of every pulse, 1 − depth halfway between two. The fourth power of a raised cosine makes each pulse a
    // short peak instead of a slow swell, which the ear hears as a beat.
    private static float PulseLevel(SynthParameters parameters, float time)
    {
        if (parameters.PulseDepth == 0)
        {
            return 1;
        }

        var wave = 0.5 + (0.5 * Math.Cos(2 * Math.PI * parameters.Pulse * time));
        var peak = wave * wave;
        peak *= peak;
        return (float)(1 - parameters.PulseDepth + (parameters.PulseDepth * peak));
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
