namespace Bagger.Core.Audio;

/// <summary>
/// A short mono sound, loaded into an <see cref="IAudioDevice"/> once and then played by its <see cref="Id"/>.
/// Samples are PCM in [−1, 1] at <see cref="SampleRate"/>.
/// </summary>
public sealed class SoundClip
{
    /// <summary>The sample rate of every built-in clip, in Hz.</summary>
    public const int DefaultSampleRate = 48_000;

    private readonly float[] _samples;

    /// <param name="id">Identifies the clip in <see cref="AudioBatch.AddOneShot"/>; at least 0.</param>
    /// <param name="sampleRate">Samples per second; at least 8000 Hz (the lowest rate Web Audio accepts).</param>
    /// <param name="samples">Mono PCM samples in [−1, 1]; copied.</param>
    public SoundClip(int id, int sampleRate, ReadOnlySpan<float> samples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8_000);
        if (samples.IsEmpty)
        {
            throw new ArgumentException("A clip needs at least one sample.", nameof(samples));
        }

        Id = id;
        SampleRate = sampleRate;
        _samples = samples.ToArray();
    }

    /// <summary>Identifies the clip in an <see cref="AudioBatch"/>.</summary>
    public int Id { get; }

    /// <summary>Samples per second.</summary>
    public int SampleRate { get; }

    /// <summary>Mono PCM samples in [−1, 1].</summary>
    public ReadOnlySpan<float> Samples => _samples;

    /// <summary>Length in seconds.</summary>
    public double Duration => (double)_samples.Length / SampleRate;
}
