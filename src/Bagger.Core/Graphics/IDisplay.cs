namespace Bagger.Core.Graphics;

/// <summary>
/// The screen mode of the page, like <see cref="IGraphicsDevice"/> for rendering: implemented with the browser's
/// Fullscreen API in Bagger.Web and with fakes in unit tests. Whether the page is in full screen is not read here: it
/// reaches the game through the <see cref="Viewport"/> report, also when the player leaves full screen with the
/// browser's own gesture.
/// </summary>
/// <remarks>
/// Browsers grant full screen only during a user gesture (a click, tap or key press), so call
/// <see cref="RequestFullscreen"/> only while handling one. A refused request changes nothing and throws nothing.
/// </remarks>
public interface IDisplay
{
    /// <summary>Asks to put the whole page into full screen; the browser may refuse.</summary>
    void RequestFullscreen();

    /// <summary>Leaves full screen; does nothing when the page is not in full screen.</summary>
    void ExitFullscreen();
}

/// <summary>An <see cref="IDisplay"/> that cannot change the screen mode: both requests do nothing.</summary>
public sealed class FixedDisplay : IDisplay
{
    /// <summary>The shared instance.</summary>
    public static FixedDisplay Instance { get; } = new();

    private FixedDisplay()
    {
    }

    /// <inheritdoc/>
    public void RequestFullscreen()
    {
    }

    /// <inheritdoc/>
    public void ExitFullscreen()
    {
    }
}
