using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Bagger.Core.Audio;

namespace Bagger.Web.Interop;

/// <summary>
/// <see cref="IAudioDevice"/> backed by the Web Audio API via JS interop. audio.js reports state changes (first
/// user gesture, hidden tab, failure) through <see cref="GameHost.OnAudioStateChanged"/>, so reading
/// <see cref="State"/> costs no interop call.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebAudioDevice : IAudioDevice
{
    public AudioState State { get; private set; } = Parse(AudioInterop.GetState());

    public void LoadClip(SoundClip clip) =>
        AudioInterop.LoadClip(clip.Id, clip.SampleRate, AsWritable(MemoryMarshal.Cast<float, int>(clip.Samples)));

    public double Submit(AudioBatch batch) =>
        AudioInterop.Submit(
            AsWritable(MemoryMarshal.Cast<float, int>(batch.Voices)),
            AsWritable(MemoryMarshal.Cast<float, int>(batch.Loops)),
            batch.MasterGain,
            batch.EffectsGain);

    /// <summary>Applies a state reported by audio.js.</summary>
    public void OnStateChanged(string state) => State = Parse(state);

    private static AudioState Parse(string state) => state switch
    {
        "locked" => AudioState.Locked,
        "running" => AudioState.Running,
        "suspended" => AudioState.Suspended,
        _ => AudioState.Unavailable,
    };

    // JS interop only marshals Span<T>, not ReadOnlySpan<T>. audio.js only reads (copies) the data.
    private static Span<int> AsWritable(ReadOnlySpan<int> span) =>
        MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(span), span.Length);
}
