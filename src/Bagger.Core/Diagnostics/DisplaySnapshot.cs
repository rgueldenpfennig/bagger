namespace Bagger.Core.Diagnostics;

/// <summary>The page's screen mode as seen by browser tests (see <see cref="Graphics.Viewport"/>).</summary>
/// <param name="FullscreenSupported">Whether the browser can put the page into full screen.</param>
/// <param name="Fullscreen">Whether the page is in full screen.</param>
public sealed record DisplaySnapshot(bool FullscreenSupported, bool Fullscreen)
{
    /// <summary>A page that is not in full screen and cannot enter it.</summary>
    public static DisplaySnapshot Windowed { get; } = new(false, false);
}
