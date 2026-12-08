using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Localization;

namespace Bagger.Core.Hud;

/// <summary>
/// What the HUD and the key help panel show right now: which of them is visible and the machine's values, already
/// translated and formatted. Records compare by value, which is the "changed" check: the host is only updated when
/// a shown value differs (see <see cref="HudPresenter"/>).
/// </summary>
/// <param name="Visible">Whether the HUD is shown.</param>
/// <param name="KeyHelpVisible">Whether the key help panel is shown.</param>
/// <param name="Tool">Name of the current tool, e.g. "Bucket".</param>
/// <param name="Fill">The tool's fill, e.g. "40%"; empty while the tool has no fill to show.</param>
/// <param name="Speed">Ground speed, e.g. "5.4 km/h".</param>
/// <param name="Camera">The camera view, e.g. "Chase".</param>
public sealed record HudModel(bool Visible, bool KeyHelpVisible, string Tool, string Fill, string Speed, string Camera)
{
    /// <summary>Nothing shown.</summary>
    public static HudModel Hidden { get; } = new(false, false, string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>A shown HUD with the machine's values in the language and units of <paramref name="locale"/>.</summary>
    /// <param name="locale">Language and unit system.</param>
    /// <param name="toolNameKey">Translation key of the current tool's name.</param>
    /// <param name="fill">The tool's fill from 0 (empty) to 1 (full), or null when it has none to show.</param>
    /// <param name="groundSpeed">Speed in m/s; its direction is not shown.</param>
    /// <param name="camera">The camera view.</param>
    /// <param name="keyHelpVisible">Whether the key help panel is shown as well.</param>
    public static HudModel Create(Localizer locale, string toolNameKey, double? fill, double groundSpeed, CameraMode camera, bool keyHelpVisible)
    {
        ArgumentNullException.ThrowIfNull(locale);
        ArgumentException.ThrowIfNullOrEmpty(toolNameKey);
        var text = locale.Text;
        return new(
            Visible: true,
            keyHelpVisible,
            text[toolNameKey],
            fill is { } value ? FormatFill(value, locale) : string.Empty,
            locale.Units.Speed(Math.Abs(groundSpeed)),
            text[camera == CameraMode.Cab ? TextKeys.CameraCab : TextKeys.CameraChase]);
    }

    /// <summary>A fill (0 to 1, clamped) as whole percent, e.g. "40%" or "40 %".</summary>
    public static string FormatFill(double fill, Localizer locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        var percent = Math.Round(Math.Clamp(double.IsNaN(fill) ? 0 : fill, 0, 1) * 100, MidpointRounding.AwayFromZero);
        return locale.Text.Format(TextKeys.HudFillValue, ("percent", locale.Numbers.Format(percent, 0)));
    }
}

/// <summary>
/// The language-dependent texts around the HUD values: the HUD's labels and the key help panel. They change only
/// with the language or the bindings, so the host receives them separately from the values.
/// </summary>
/// <param name="Label">Accessible name of the HUD.</param>
/// <param name="ToolLabel">Label of <see cref="HudModel.Tool"/>.</param>
/// <param name="FillLabel">Label of <see cref="HudModel.Fill"/>.</param>
/// <param name="SpeedLabel">Label of <see cref="HudModel.Speed"/>.</param>
/// <param name="CameraLabel">Label of <see cref="HudModel.Camera"/>.</param>
/// <param name="KeyHelp">The key help panel.</param>
public sealed record HudTexts(string Label, string ToolLabel, string FillLabel, string SpeedLabel, string CameraLabel, KeyHelpModel KeyHelp)
{
    /// <summary>The texts for <paramref name="bindings"/> in the language of <paramref name="text"/>.</summary>
    public static HudTexts Create(Translations text, IInputBindings bindings)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(
            text[TextKeys.HudLabel],
            text[TextKeys.HudTool],
            text[TextKeys.HudFill],
            text[TextKeys.HudSpeed],
            text[TextKeys.HudCamera],
            Hud.KeyHelp.Create(bindings, text));
    }
}
