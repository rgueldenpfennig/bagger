using Bagger.Core.Diagnostics;

namespace Bagger.Core.Audio;

/// <summary>
/// Decides what reaches the <see cref="IAudioDevice"/>: collects the one-shots of a frame and sends them in one
/// <see cref="IAudioDevice.Submit"/> call at <see cref="EndFrame"/>. Nothing is attempted while the device is not
/// <see cref="AudioState.Running"/>: one-shots requested then are dropped, not delayed, so a locked or hidden page
/// does not play a burst of old sounds later. The clips are loaded once, the first time the device runs. The
/// <see cref="Volume"/> goes with every submit, so a change is heard from the next frame on.
/// </summary>
public sealed class SoundPlayer
{
    private readonly IAudioDevice _device;
    private readonly Dictionary<int, SoundClip> _clips = [];
    private readonly AudioBatch _batch = new();
    private bool _clipsLoaded;

    /// <param name="device">Where the sound goes.</param>
    /// <param name="clips">Every clip the player can play; ids must be unique.</param>
    public SoundPlayer(IAudioDevice device, IEnumerable<SoundClip> clips)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(clips);
        _device = device;
        foreach (var clip in clips)
        {
            ArgumentNullException.ThrowIfNull(clip, nameof(clips));
            if (!_clips.TryAdd(clip.Id, clip))
            {
                throw new ArgumentException($"Duplicate clip id {clip.Id}.", nameof(clips));
            }
        }
    }

    /// <summary>Master and effects volume and mute, applied at every <see cref="EndFrame"/> while the device runs.</summary>
    public AudioVolume Volume { get; set; } = AudioVolume.Default;

    /// <summary>The device's current state.</summary>
    public AudioState State => _device.State;

    /// <summary>One-shots sent to the device so far (dropped ones are not counted).</summary>
    public long OneShotsPlayed { get; private set; }

    /// <summary>RMS level of the master output as measured at the last <see cref="EndFrame"/>; 0 while not running.</summary>
    public double OutputLevel { get; private set; }

    /// <summary>
    /// Plays clip <paramref name="clipId"/> once, with the next <see cref="EndFrame"/>. Returns false, and plays
    /// nothing, while the device is not <see cref="AudioState.Running"/>.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="clipId"/> is not one of the player's clips.</exception>
    public bool PlayOneShot(int clipId, float gain = 1f, float pitch = 1f)
    {
        if (!_clips.ContainsKey(clipId))
        {
            throw new ArgumentException($"Unknown clip id {clipId}.", nameof(clipId));
        }

        if (_device.State != AudioState.Running)
        {
            return false;
        }

        _batch.AddOneShot(clipId, gain, pitch);
        return true;
    }

    /// <summary>
    /// Ends the frame: while the device runs, loads the clips (the first time) and submits this frame's one-shots
    /// with the <see cref="Volume"/>'s gains in one call, which also measures <see cref="OutputLevel"/>. Otherwise makes
    /// no device call at all.
    /// </summary>
    public void EndFrame()
    {
        if (_device.State != AudioState.Running)
        {
            _batch.Clear();
            OutputLevel = 0;
            return;
        }

        if (!_clipsLoaded)
        {
            foreach (var clip in _clips.Values)
            {
                _device.LoadClip(clip);
            }

            _clipsLoaded = true;
        }

        _batch.MasterGain = (float)Volume.MasterGain;
        _batch.EffectsGain = (float)Volume.EffectsGain;
        OutputLevel = _device.Submit(_batch);
        OneShotsPlayed += _batch.Count;
        _batch.Clear();
    }

    /// <summary>The audio section of the <see cref="EngineSnapshot"/>.</summary>
    public AudioSnapshot Snapshot() => new(State, OneShotsPlayed, OutputLevel, Volume.Master, Volume.Effects, Volume.Muted, Volume.MasterGain);
}
