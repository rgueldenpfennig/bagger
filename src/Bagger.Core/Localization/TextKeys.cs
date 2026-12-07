namespace Bagger.Core.Localization;

/// <summary>
/// Keys of the player-facing texts in the translation tables (<see cref="Translations"/>). Every key
/// used in code is listed here; a unit test checks that each one exists in every table.
/// </summary>
public static class TextKeys
{
    /// <summary>Each language's own name, e.g. "Deutsch"; used in the language list.</summary>
    public const string LanguageName = "language.name";

    /// <summary>Decimal separator of numbers, e.g. "," in German.</summary>
    public const string DecimalSeparator = "number.decimalSeparator";

    /// <summary>Thousands separator of numbers, e.g. "." in German.</summary>
    public const string GroupSeparator = "number.groupSeparator";

    /// <summary>The game's name, shown as the main-menu title.</summary>
    public const string AppTitle = "app.title";

    /// <summary>Accessible name of the game canvas.</summary>
    public const string CanvasLabel = "app.canvasLabel";

    /// <summary>Status shown when the browser has no WebGL2.</summary>
    public const string WebGl2Unsupported = "app.webGl2Unsupported";

    /// <summary>Button that closes a screen.</summary>
    public const string Back = "common.back";

    /// <summary>Button that opens the settings screen.</summary>
    public const string Settings = "menu.settings";

    /// <summary>Main-menu button that starts free play.</summary>
    public const string FreePlay = "mainMenu.freePlay";

    /// <summary>Title of the pause screen.</summary>
    public const string PauseTitle = "pause.title";

    /// <summary>Pause-screen button that resumes play.</summary>
    public const string Resume = "pause.resume";

    /// <summary>Pause-screen button that returns to the main menu.</summary>
    public const string MainMenu = "pause.mainMenu";

    /// <summary>Title of the settings screen.</summary>
    public const string SettingsTitle = "settings.title";

    /// <summary>Label of the language choice.</summary>
    public const string Language = "settings.language";

    /// <summary>Label of the unit-system choice.</summary>
    public const string Units = "settings.units";

    /// <summary>Name of <see cref="UnitSystem.Metric"/>.</summary>
    public const string UnitsMetric = "settings.units.metric";

    /// <summary>Name of <see cref="UnitSystem.Imperial"/>.</summary>
    public const string UnitsImperial = "settings.units.imperial";

    /// <summary>Frame-rate readout; placeholder <c>{fps}</c>.</summary>
    public const string FrameRate = "debug.frameRate";

    /// <summary>Frame-rate readout before the first measurement.</summary>
    public const string FrameRateUnknown = "debug.frameRateUnknown";
}
