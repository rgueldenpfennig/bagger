using Bagger.Core.Diagnostics;

namespace Bagger.Core.Audio;

/// <summary>
/// Decides what reaches the <see cref="IAudioDevice"/>: collects the one-shots and loops of a frame and sends them in one
/// <see cref="IAudioDevice.Submit"/> call at <see cref="EndFrame"/>. A loop plays only while every frame asks for it
/// again (<see cref="PlayLoop"/>), so a voice the game stops asking for falls silent. Nothing is attempted while the
/// device is not <see cref="AudioState.Running"/>: one-shots requested then are dropped, not delayed, so a locked or
/// hidden page does not play a burst of old sounds later. The clips are loaded once, the first time the device runs. The
/// <see cref="Volume"/> goes with every submit, so a change is heard from the next frame on.
/// </summary>
public sealed class SoundPlayer
{
    private readonly IAudioDevice _device;
    private readonly Dictionary<int, SoundClip> _clips = [];
    private readonly AudioBatch _batch = new();
    private List<LoopVoice> _loops = new(8);
    private List<LoopVoice> _sentLoops = new(8);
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
    /// Keeps clip <paramref name="clipId"/> looping through this frame as voice <paramref name="voiceId"/> (see
    /// <see cref="AudioBatch.AddLoop"/>); call it every frame for as long as it should sound. Returns false, and plays
    /// nothing, while the device is not <see cref="AudioState.Running"/>.
    /// </summary>
    /// <param name="voiceId">Names the voice in the snapshot, e.g. <c>"engine"</c>.</param>
    /// <param name="clipId">One of the player's clips, made to loop; at most one voice per clip and frame.</param>
    /// <param name="gain">Linear gain, at least 0.</param>
    /// <param name="pitch">Playback rate, above 0.</param>
    /// <exception cref="ArgumentException"><paramref name="clipId"/> is not one of the player's clips or already loops in this frame.</exception>
    public bool PlayLoop(string voiceId, int clipId, float gain, float pitch)
    {
        ArgumentException.ThrowIfNullOrEmpty(voiceId);
        if (!_clips.ContainsKey(clipId))
        {
            throw new ArgumentException($"Unknown clip id {clipId}.", nameof(clipId));
        }

        if (_device.State != AudioState.Running)
        {
            return false;
        }

        _batch.AddLoop(clipId, gain, pitch);
        _loops.Add(new(voiceId, gain, pitch));
        return true;
    }

    /// <summary>
    /// Ends the frame: while the device runs, loads the clips (the first time) and submits this frame's one-shots and
    /// loops with the <see cref="Volume"/>'s gains in one call, which also measures <see cref="OutputLevel"/>. Otherwise
    /// makes no device call at all.
    /// </summary>
    public void EndFrame()
    {
        (_sentLoops, _loops) = (_loops, _sentLoops);
        _loops.Clear();
        if (_device.State != AudioState.Running)
        {
            _batch.Clear();
            _sentLoops.Clear();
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

    /// <summary>The audio section of the <see cref="EngineSnapshot"/>, with the loops sent at the last <see cref="EndFrame"/>.</summary>
    public AudioSnapshot Snapshot()
    {
        var voices = _sentLoops.Count == 0 ? Array.Empty<VoiceSnapshot>() : new VoiceSnapshot[_sentLoops.Count];
        for (var i = 0; i < voices.Length; i++)
        {
            var loop = _sentLoops[i];
            voices[i] = new(loop.Id, loop.Gain, loop.Pitch);
        }

        return new(State, OneShotsPlayed, OutputLevel, Volume.Master, Volume.Effects, Volume.Muted, Volume.MasterGain) { Voices = voices };
    }

    private readonly record struct LoopVoice(string Id, float Gain, float Pitch);
}
