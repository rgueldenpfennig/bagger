using System.Diagnostics.CodeAnalysis;

namespace Bagger.Core.Ui;

/// <summary>
/// Decides when the HTML renderer needs a new model: only when the top screen's view model actually
/// changed since the last update. This keeps the interop call off the per-frame path.
/// </summary>
/// <param name="screens">The stack to present.</param>
public sealed class UiPresenter(ScreenStack screens)
{
    private readonly ScreenStack _screens = screens ?? throw new ArgumentNullException(nameof(screens));

    // The renderer starts with no screen shown, which is what "null" describes.
    private string _lastJson = ScreenJson.Serialize(null);
    private long _lastVersion;

    /// <summary>
    /// Returns true and the serialized model when it differs from the last one returned; false when
    /// nothing changed (no push needed).
    /// </summary>
    public bool TryTakeUpdate([NotNullWhen(true)] out string? json)
    {
        json = null;
        if (_screens.Version == _lastVersion)
        {
            return false;
        }

        _lastVersion = _screens.Version;
        var current = ScreenJson.Serialize(_screens.CreateViewModel());
        if (current == _lastJson)
        {
            return false;
        }

        _lastJson = current;
        json = current;
        return true;
    }
}
