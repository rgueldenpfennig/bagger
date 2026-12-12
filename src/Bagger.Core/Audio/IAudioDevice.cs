namespace Bagger.Core.Audio;

/// <summary>
/// The sound output as seen by game code, like <see cref="Graphics.IGraphicsDevice"/> for rendering. Implemented
/// with Web Audio in Bagger.Web and with fakes in unit tests. Audio is output only: nothing it reports may feed
/// back into the simulation.
/// </summary>
/// <remarks>
/// Clips are loaded once (<see cref="LoadClip"/>); each frame, <see cref="Submit"/> sends every new one-shot and every
/// loop that should keep playing in one call. Call neither while the device is not <see cref="AudioState.Running"/> (<see cref="SoundPlayer"/> does
/// this): before the first user gesture no sound may even be attempted.
/// </remarks>
public interface IAudioDevice
{
    /// <summary>Whether the device can play sound now. May change between frames (user gesture, hidden tab).</summary>
    AudioState State { get; }

    /// <summary>Makes <paramref name="clip"/> playable by its id. Loading an id again replaces the clip.</summary>
    void LoadClip(SoundClip clip);

    /// <summary>
    /// Applies the output gains of <paramref name="batch"/>, then starts its one-shots, keeps exactly its loops playing
    /// (starts new ones, applies the gain and pitch of running ones, fades out and stops the others) and returns the
    /// RMS level of the master output, measured at the same time; 0 for silence. Everything goes to the backend in one
    /// call, also when the batch is empty. Loops follow gain and pitch smoothly, so a frame's step is not heard as a click.
    /// </summary>
    double Submit(AudioBatch batch);
}

/// <summary>An <see cref="IAudioDevice"/> without output: always <see cref="AudioState.Unavailable"/>.</summary>
public sealed class SilentAudioDevice : IAudioDevice
{
    /// <summary>The shared instance.</summary>
    public static SilentAudioDevice Instance { get; } = new();

    private SilentAudioDevice()
    {
    }

    /// <inheritdoc/>
    public AudioState State => AudioState.Unavailable;

    /// <inheritdoc/>
    public void LoadClip(SoundClip clip) => ArgumentNullException.ThrowIfNull(clip);

    /// <inheritdoc/>
    public double Submit(AudioBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return 0;
    }
}
