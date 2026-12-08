namespace Bagger.Core.Audio;

/// <summary>Whether an <see cref="IAudioDevice"/> can play sound.</summary>
public enum AudioState
{
    /// <summary>
    /// Waiting for the first user gesture (click, tap or key press): browsers only start audio from inside one.
    /// Nothing is played until then.
    /// </summary>
    Locked,

    /// <summary>Sound plays.</summary>
    Running,

    /// <summary>Paused by the host, e.g. while the browser tab is hidden; resumes by itself.</summary>
    Suspended,

    /// <summary>There is no audio output, or it failed to start; the game runs without sound.</summary>
    Unavailable,
}
