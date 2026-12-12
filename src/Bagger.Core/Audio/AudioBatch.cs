namespace Bagger.Core.Audio;

/// <summary>
/// Reusable per-frame list of voices, laid out for a single interop call: <see cref="FloatsPerVoice"/> floats per
/// voice (clip id, gain, pitch) in one array for the one-shots (<see cref="Voices"/>) and one for the looped voices
/// (<see cref="Loops"/>). Clear and refill it every frame; it does not allocate once its capacity is reached. The output
/// gains (<see cref="MasterGain"/>, <see cref="EffectsGain"/>) travel in the same call and are kept by
/// <see cref="Clear"/>.
/// </summary>
/// <remarks>
/// A one-shot plays once from the start. A loop keeps playing for as long as every frame's batch lists it, with that
/// frame's gain and pitch; a frame without it stops it. So nothing keeps sounding that the game no longer asks for.
/// </remarks>
public sealed class AudioBatch
{
    /// <summary>Floats per voice in <see cref="Voices"/>: clip id, gain, pitch.</summary>
    public const int FloatsPerVoice = 3;

    private float[] _voices;
    private float[] _loops;
    private float _masterGain = 1f;
    private float _effectsGain = 1f;

    /// <summary>Creates an empty batch with room for <paramref name="capacity"/> voices.</summary>
    public AudioBatch(int capacity = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _voices = new float[capacity * FloatsPerVoice];
        _loops = new float[capacity * FloatsPerVoice];
    }

    /// <summary>Number of one-shots in the batch.</summary>
    public int Count { get; private set; }

    /// <summary>The one-shots, <see cref="FloatsPerVoice"/> floats each: clip id, gain, pitch.</summary>
    public ReadOnlySpan<float> Voices => _voices.AsSpan(0, Count * FloatsPerVoice);

    /// <summary>Number of looped voices in the batch.</summary>
    public int LoopCount { get; private set; }

    /// <summary>The looped voices, <see cref="FloatsPerVoice"/> floats each: clip id, gain, pitch.</summary>
    public ReadOnlySpan<float> Loops => _loops.AsSpan(0, LoopCount * FloatsPerVoice);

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
    public void AddOneShot(int clipId, float gain = 1f, float pitch = 1f) => Count = Add(ref _voices, Count, clipId, gain, pitch);

    /// <summary>
    /// Keeps clip <paramref name="clipId"/> looping through this frame: started if it was not in the last frame's batch,
    /// else changed to this <paramref name="gain"/> and <paramref name="pitch"/>. A clip loops at most once at a time.
    /// </summary>
    /// <param name="clipId">A clip loaded with <see cref="IAudioDevice.LoadClip"/>.</param>
    /// <param name="gain">Linear gain, at least 0 (1 = as recorded).</param>
    /// <param name="pitch">Playback rate, above 0 (1 = as recorded).</param>
    /// <exception cref="ArgumentException">The clip already loops in this batch.</exception>
    public void AddLoop(int clipId, float gain, float pitch)
    {
        for (var i = 0; i < LoopCount; i++)
        {
            if ((int)_loops[i * FloatsPerVoice] == clipId)
            {
                throw new ArgumentException($"Clip {clipId} already loops in this batch.", nameof(clipId));
            }
        }

        LoopCount = Add(ref _loops, LoopCount, clipId, gain, pitch);
    }

    /// <summary>The one-shot at <paramref name="index"/>.</summary>
    public (int ClipId, float Gain, float Pitch) this[int index] => Get(_voices, Count, index);

    /// <summary>The looped voice at <paramref name="index"/>.</summary>
    public (int ClipId, float Gain, float Pitch) GetLoop(int index) => Get(_loops, LoopCount, index);

    /// <summary>Removes all one-shots and loops (keeps the capacity and the gains).</summary>
    public void Clear()
    {
        Count = 0;
        LoopCount = 0;
    }

    // Appends a voice to `voices`, which holds `count` of them, and returns the new count.
    private static int Add(ref float[] voices, int count, int clipId, float gain, float pitch)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clipId);
        ArgumentOutOfRangeException.ThrowIfNegative(gain);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pitch);
        var offset = count * FloatsPerVoice;
        if (offset == voices.Length)
        {
            Array.Resize(ref voices, voices.Length * 2);
        }

        voices[offset] = clipId;
        voices[offset + 1] = gain;
        voices[offset + 2] = pitch;
        return count + 1;
    }

    private static (int ClipId, float Gain, float Pitch) Get(float[] voices, int count, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);
        var offset = index * FloatsPerVoice;
        return ((int)voices[offset], voices[offset + 1], voices[offset + 2]);
    }
}
