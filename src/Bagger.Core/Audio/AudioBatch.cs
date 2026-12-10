namespace Bagger.Core.Audio;

/// <summary>
/// Reusable per-frame list of voices, laid out for a single interop call: <see cref="FloatsPerVoice"/> floats per
/// voice (clip id, gain, pitch) in one array. Clear and refill it every frame; it does not allocate once its
/// capacity is reached. The output gains (<see cref="MasterGain"/>, <see cref="EffectsGain"/>) travel in the same call
/// and are kept by <see cref="Clear"/>.
/// </summary>
public sealed class AudioBatch
{
    /// <summary>Floats per voice in <see cref="Voices"/>: clip id, gain, pitch.</summary>
    public const int FloatsPerVoice = 3;

    private float[] _voices;
    private float _masterGain = 1f;
    private float _effectsGain = 1f;

    /// <summary>Creates an empty batch with room for <paramref name="capacity"/> voices.</summary>
    public AudioBatch(int capacity = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _voices = new float[capacity * FloatsPerVoice];
    }

    /// <summary>Number of voices in the batch.</summary>
    public int Count { get; private set; }

    /// <summary>The voices, <see cref="FloatsPerVoice"/> floats each: clip id, gain, pitch.</summary>
    public ReadOnlySpan<float> Voices => _voices.AsSpan(0, Count * FloatsPerVoice);

    /// <summary>Linear gain of the master output, which every sound passes; at least 0 (1 = unchanged).</summary>
    public float MasterGain
    {
        get => _masterGain;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _masterGain = value;
        }
    }

    /// <summary>Linear gain of the effects bus, which every one-shot passes before the master; at least 0 (1 = unchanged).</summary>
    public float EffectsGain
    {
        get => _effectsGain;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _effectsGain = value;
        }
    }

    /// <summary>Plays clip <paramref name="clipId"/> once from the start.</summary>
    /// <param name="clipId">A clip loaded with <see cref="IAudioDevice.LoadClip"/>.</param>
    /// <param name="gain">Linear gain, at least 0 (1 = as recorded).</param>
    /// <param name="pitch">Playback rate, above 0 (1 = as recorded, 2 = one octave up and half as long).</param>
    public void AddOneShot(int clipId, float gain = 1f, float pitch = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipId);
        ArgumentOutOfRangeException.ThrowIfNegative(gain);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pitch);
        var offset = Count * FloatsPerVoice;
        if (offset == _voices.Length)
        {
            Array.Resize(ref _voices, _voices.Length * 2);
        }

        _voices[offset] = clipId;
        _voices[offset + 1] = gain;
        _voices[offset + 2] = pitch;
        Count++;
    }

    /// <summary>The voice at <paramref name="index"/>.</summary>
    public (int ClipId, float Gain, float Pitch) this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            var offset = index * FloatsPerVoice;
            return ((int)_voices[offset], _voices[offset + 1], _voices[offset + 2]);
        }
    }

    /// <summary>Removes all voices (keeps the capacity and the gains).</summary>
    public void Clear() => Count = 0;
}
