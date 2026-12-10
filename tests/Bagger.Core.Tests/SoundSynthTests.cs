using Bagger.Core.Audio;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SoundSynthTests
{
    private static readonly SynthParameters Tone = new(Waveform.Sine, 440, 440, new Envelope(0.01f, 0.02f, 0.07f));

    [TestMethod]
    public void Render_SameParameters_GiveTheSameSamples()
    {
        var parameters = Tone with { Waveform = Waveform.Square, EndFrequency = 220, Noise = 0.5f, Seed = 42 };

        var first = SoundSynth.Render(parameters);
        var second = SoundSynth.Render(parameters);

        CollectionAssert.AreEqual(first, second);
    }

    [TestMethod]
    public void Render_OtherSeed_GivesOtherNoise()
    {
        var parameters = Tone with { Noise = 0.5f, Seed = 1 };

        var first = SoundSynth.Render(parameters);
        var second = SoundSynth.Render(parameters with { Seed = 2 });

        CollectionAssert.AreNotEqual(first, second);
    }

    [TestMethod]
    public void Render_LengthIsEnvelopeDurationTimesSampleRate()
    {
        var samples = SoundSynth.Render(Tone, 48_000);

        Assert.HasCount(4_800, samples);
    }

    [TestMethod]
    public void Render_TinyDuration_GivesAtLeastOneSample()
    {
        var samples = SoundSynth.Render(Tone with { Envelope = new Envelope(0, 0, 1e-9f) });

        Assert.HasCount(1, samples);
    }

    [TestMethod]
    [DataRow(Waveform.Sine)]
    [DataRow(Waveform.Square)]
    [DataRow(Waveform.Triangle)]
    [DataRow(Waveform.Sawtooth)]
    [DataRow(Waveform.Noise)]
    public void Render_EveryWaveform_StaysInRangeAndIsAudible(Waveform waveform)
    {
        var samples = SoundSynth.Render(Tone with { Waveform = waveform });

        Assert.IsTrue(samples.All(sample => sample is >= -1f and <= 1f));
        Assert.IsGreaterThan(0.1, Rms(samples));
    }

    [TestMethod]
    public void Render_StartsAndEndsSilent()
    {
        var samples = SoundSynth.Render(Tone with { Waveform = Waveform.Square });

        Assert.AreEqual(0f, samples[0]);
        Assert.IsLessThan(0.01f, Math.Abs(samples[^1]));
    }

    [TestMethod]
    public void Render_Gain_ScalesTheSamples()
    {
        var full = SoundSynth.Render(Tone);
        var half = SoundSynth.Render(Tone with { Gain = 0.5f });

        Assert.AreEqual(Rms(full) / 2, Rms(half), 1e-6);
    }

    [TestMethod]
    public void Render_SineAt440Hz_Crosses880TimesPerSecond()
    {
        var samples = SoundSynth.Render(Tone with { Envelope = new Envelope(0, 1, 0) }, 48_000);

        var crossings = 0;
        for (var i = 1; i < samples.Length; i++)
        {
            if (Math.Sign(samples[i - 1]) != Math.Sign(samples[i]) && samples[i] != 0)
            {
                crossings++;
            }
        }

        Assert.AreEqual(880, crossings, 2);
    }

    [TestMethod]
    public void Render_Glide_EndsAtTheEndFrequency()
    {
        // A one-second glide from 100 Hz to 1600 Hz: the last 0.1 s is close to 1600 Hz, the first close to 100 Hz.
        var samples = SoundSynth.Render(Tone with { Frequency = 100, EndFrequency = 1_600, Envelope = new Envelope(0, 1, 0) }, 48_000);

        Assert.IsLessThan(CrossingsIn(samples, 43_200, 48_000) / 8, CrossingsIn(samples, 0, 4_800));
    }

    [TestMethod]
    public void CreateClip_HasTheIdSampleRateAndSamples()
    {
        var clip = SoundSynth.CreateClip(7, Tone, 22_050);

        Assert.AreEqual(7, clip.Id);
        Assert.AreEqual(22_050, clip.SampleRate);
        Assert.AreEqual(0.1, clip.Duration, 1e-4);
        CollectionAssert.AreEqual(SoundSynth.Render(Tone, 22_050), clip.Samples.ToArray());
    }

    [TestMethod]
    public void Render_InvalidParameters_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => SoundSynth.Render(null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone, 100));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Frequency = 0 }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { EndFrequency = -1 }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Envelope = new Envelope(-1, 0, 1) }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Envelope = new Envelope(0, -1, 1) }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Envelope = new Envelope(0, 1, -1) }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Envelope = default }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Noise = 1.5f }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Noise = -0.5f }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Gain = 2 }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Gain = -1 }));
    }

    [TestMethod]
    public void Render_Pulse_PeaksOnTheBeatAndDipsBetween()
    {
        // A steady square at full level, pulsed 10 times a second to a quarter: samples are ±level.
        var steady = new SynthParameters(Waveform.Square, 100, 100, new Envelope(0, 1, 0));

        var samples = SoundSynth.Render(steady with { Pulse = 10, PulseDepth = 0.75f });

        Assert.AreEqual(1f, Math.Abs(samples[0]), 1e-6f, "on the beat");
        Assert.AreEqual(1f, Math.Abs(samples[4_800]), 1e-6f, "on the next beat");
        Assert.AreEqual(0.25f, Math.Abs(samples[2_400]), 1e-6f, "halfway between two beats");
        Assert.IsLessThan(0.6f, Math.Abs(samples[1_200]), "a pulse is a short peak, not a slow swell");
    }

    [TestMethod]
    public void Render_PulseDepthZero_IsSteady()
    {
        var steady = new SynthParameters(Waveform.Square, 100, 100, new Envelope(0, 0.1f, 0));

        var samples = SoundSynth.Render(steady with { Pulse = 10 });

        Assert.IsTrue(samples.All(sample => Math.Abs(sample) == 1f));
    }

    [TestMethod]
    public void Render_LowPass_KeepsLowTonesAndDampsHighOnes()
    {
        var loop = new Envelope(0, 1, 0);
        var low = new SynthParameters(Waveform.Sine, 50, 50, loop);
        var high = low with { Frequency = 5_000, EndFrequency = 5_000 };

        var lowRatio = Rms(SoundSynth.Render(low with { LowPass = 200 })) / Rms(SoundSynth.Render(low));
        var highRatio = Rms(SoundSynth.Render(high with { LowPass = 200 })) / Rms(SoundSynth.Render(high));

        Assert.IsGreaterThan(0.9, lowRatio, "an octave and more below the cutoff: nearly unchanged");
        Assert.IsLessThan(0.01, highRatio, "almost five octaves above: −40 dB and more");
    }

    [TestMethod]
    public void Render_LowPassedLoop_HasNoStepAtItsSeam()
    {
        var samples = SoundSynth.Render(new SynthParameters(Waveform.Square, 50, 50, new Envelope(0, 1, 0), LowPass: 150));
        var largestStep = 0f;
        for (var i = 1; i < samples.Length; i++)
        {
            largestStep = Math.Max(largestStep, Math.Abs(samples[i] - samples[i - 1]));
        }

        Assert.IsLessThanOrEqualTo(largestStep, Math.Abs(samples[0] - samples[^1]), "From the last sample back to the first is a step like any other.");
        Assert.IsGreaterThan(0.1f, Math.Abs(samples[0]), "The filter starts where the loop's end left it, not at silence.");
    }

    [TestMethod]
    public void Render_InvalidPulse_Throws()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { Pulse = -1 }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { PulseDepth = -0.1f }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { PulseDepth = 1.1f }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SoundSynth.Render(Tone with { LowPass = -1 }));
    }

    [TestMethod]
    public void Envelope_RisesHoldsAndFalls()
    {
        var envelope = new Envelope(0.1f, 0.2f, 0.1f);

        Assert.AreEqual(0.4f, envelope.Duration, 1e-6f);
        Assert.AreEqual(0f, envelope.LevelAt(-0.1f));
        Assert.AreEqual(0.5f, envelope.LevelAt(0.05f), 1e-5f);
        Assert.AreEqual(1f, envelope.LevelAt(0.2f));
        Assert.AreEqual(0.25f, envelope.LevelAt(0.35f), 1e-4f);
        Assert.AreEqual(0f, envelope.LevelAt(0.4f));
    }

    [TestMethod]
    public void SoundClip_ValidatesItsArguments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SoundClip(-1, 48_000, [0f]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SoundClip(1, 4_000, [0f]));
        Assert.ThrowsExactly<ArgumentException>(() => new SoundClip(1, 48_000, []));
    }

    private static double Rms(float[] samples) => Math.Sqrt(samples.Sum(sample => (double)sample * sample) / samples.Length);

    private static int CrossingsIn(float[] samples, int from, int to)
    {
        var crossings = 0;
        for (var i = from + 1; i < to; i++)
        {
            if ((samples[i - 1] < 0) != (samples[i] < 0))
            {
                crossings++;
            }
        }

        return crossings;
    }
}
