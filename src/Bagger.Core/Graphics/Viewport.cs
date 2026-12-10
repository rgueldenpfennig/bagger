namespace Bagger.Core.Graphics;

/// <summary>The browser window the game fills, as the host reports it whenever it changes.</summary>
/// <param name="Width">Width in CSS pixels.</param>
/// <param name="Height">Height in CSS pixels.</param>
/// <param name="DevicePixelRatio">Device pixels per CSS pixel (the browser's <c>devicePixelRatio</c>).</param>
/// <param name="TouchScreen">Whether the primary pointer is a finger (CSS <c>pointer: coarse</c>): a phone or tablet.</param>
/// <param name="FullscreenSupported">
/// Whether the browser can put the page into full screen (<c>document.fullscreenEnabled</c> or its <c>webkit</c>-prefixed
/// equivalent); iPhone Safari cannot.
/// </param>
/// <param name="Fullscreen">Whether the page is in full screen now (<c>document.fullscreenElement</c> is set).</param>
public readonly record struct Viewport(float Width, float Height, double DevicePixelRatio, bool TouchScreen, bool FullscreenSupported = false, bool Fullscreen = false)
{
    /// <summary>Whether the viewport is taller than wide.</summary>
    public bool IsPortrait => Height > Width;

    /// <summary>Whether a touch device is held upright, which the game asks the player to turn sideways.</summary>
    public bool NeedsRotation => TouchScreen && IsPortrait;

    /// <summary>
    /// Whether the game offers full screen: the browser supports it and the device is not a touch screen held upright,
    /// where the rotate hint covers everything anyway. Desktops get it too, for players who do not know <c>F11</c>.
    /// </summary>
    public bool OffersFullscreen => FullscreenSupported && !NeedsRotation;
}

/// <summary>How many drawing-buffer pixels the game renders per CSS pixel.</summary>
public static class PixelRatio
{
    /// <summary>
    /// The largest ratio used. Phones report 3 or more, which would render 9 times the pixels of the CSS size; beyond 2
    /// the difference is hard to see, but it costs frame rate and battery.
    /// </summary>
    public const double Max = 2;

    /// <summary>
    /// The ratio to render with for a display with <paramref name="devicePixelRatio"/>: the device's ratio, capped at
    /// <paramref name="max"/>. An unknown ratio (not a positive number) gives 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="max"/> is not a positive number.</exception>
    public static double Effective(double devicePixelRatio, double max = Max)
    {
        if (!(max > 0) || double.IsInfinity(max))
        {
            throw new ArgumentOutOfRangeException(nameof(max), max, "The cap must be a positive number.");
        }

        return devicePixelRatio > 0 && double.IsFinite(devicePixelRatio) ? Math.Min(devicePixelRatio, max) : Math.Min(1, max);
    }
}
