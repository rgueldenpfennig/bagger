using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/audio.js (registered as module "bagger/audio" in main.js).</summary>
/// <remarks>Float data travels as raw IEEE-754 bits in a <c>Span&lt;int&gt;</c>, as in <see cref="WebGlInterop"/>.</remarks>
[SupportedOSPlatform("browser")]
internal static partial class AudioInterop
{
    private const string Module = "bagger/audio";

    /// <returns><c>"locked"</c>, <c>"running"</c>, <c>"suspended"</c> or <c>"unavailable"</c>.</returns>
    [JSImport("getState", Module)]
    internal static partial string GetState();

    /// <param name="id">C#-assigned clip id.</param>
    /// <param name="sampleRate">Samples per second.</param>
    /// <param name="sampleBits">Mono samples as raw float bits.</param>
    [JSImport("loadClip", Module)]
    internal static partial void LoadClip(int id, int sampleRate, [JSMarshalAs<JSType.MemoryView>] Span<int> sampleBits);

    /// <param name="voiceBits">Clip id, gain and pitch per one-shot as raw float bits.</param>
    /// <param name="loopBits">Clip id, gain and pitch per looped voice as raw float bits; loops not listed stop.</param>
    /// <param name="masterGain">Linear gain of the master output.</param>
    /// <param name="effectsGain">Linear gain of the effects bus.</param>
    /// <returns>The RMS level of the master output.</returns>
    [JSImport("submit", Module)]
    internal static partial double Submit(
        [JSMarshalAs<JSType.MemoryView>] Span<int> voiceBits,
        [JSMarshalAs<JSType.MemoryView>] Span<int> loopBits,
        double masterGain,
        double effectsGain);
}
