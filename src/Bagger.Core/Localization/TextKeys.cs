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

    /// <summary>Main-menu note with the game's version; placeholder <c>{version}</c>.</summary>
    public const string Version = "mainMenu.version";

    /// <summary>Title of the pause screen.</summary>
    public const string PauseTitle = "pause.title";

    /// <summary>Pause-screen button that resumes play.</summary>
    public const string Resume = "pause.resume";

    /// <summary>Pause-screen button that opens the level menu.</summary>
    public const string Levels = "pause.levels";

    /// <summary>Title of the level menu.</summary>
    public const string LevelsTitle = "levels.title";

    /// <summary>Level: flat ground.</summary>
    public const string LevelFlat = "levels.flat";

    /// <summary>Level: a ramp rising to a plateau.</summary>
    public const string LevelTestSlope = "levels.testSlope";

    /// <summary>Level: a dug pit.</summary>
    public const string LevelTestPit = "levels.testPit";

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

    /// <summary>Corner button that opens the garage; names its key.</summary>
    public const string GarageButton = "garage.button";

    /// <summary>Title of the garage screen.</summary>
    public const string GarageTitle = "garage.title";

    /// <summary>Label of the undercarriage choice.</summary>
    public const string GarageUndercarriage = "garage.undercarriage";

    /// <summary>Label of the tool choice.</summary>
    public const string GarageTool = "garage.tool";

    /// <summary>A tool option; placeholders <c>{name}</c> and <c>{capacity}</c>.</summary>
    public const string GarageToolOption = "garage.toolOption";

    /// <summary>Garage button that respawns the excavator with the selection.</summary>
    public const string GarageRespawn = "garage.respawn";

    /// <summary>Garage error: a slot has no part; placeholder <c>{component}</c>.</summary>
    public const string GarageErrorMissing = "garage.error.missing";

    /// <summary>Garage error: the tool does not fit the quick coupler; placeholder <c>{tool}</c>.</summary>
    public const string GarageErrorCoupler = "garage.error.coupler";

    /// <summary>Garage error: a part is not in the catalog; placeholder <c>{part}</c>.</summary>
    public const string GarageErrorUnknownPart = "garage.error.unknownPart";

    /// <summary>Name of the undercarriage slot.</summary>
    public const string PartUndercarriage = "part.undercarriage";

    /// <summary>Crawler-track undercarriage.</summary>
    public const string PartTracked = "part.undercarriage.tracked";

    /// <summary>Wheeled undercarriage.</summary>
    public const string PartWheeled = "part.undercarriage.wheeled";

    /// <summary>Upper structure (house).</summary>
    public const string PartUpperStructure = "part.upperStructure";

    /// <summary>Boom.</summary>
    public const string PartBoom = "part.boom";

    /// <summary>Stick (arm, dipper).</summary>
    public const string PartStick = "part.stick";

    /// <summary>Name of the tool slot.</summary>
    public const string PartTool = "part.tool";

    /// <summary>Digging bucket with teeth.</summary>
    public const string PartBucket = "part.tool.bucket";

    /// <summary>Ditch-cleaning bucket.</summary>
    public const string PartDitchBucket = "part.tool.ditchBucket";
}
