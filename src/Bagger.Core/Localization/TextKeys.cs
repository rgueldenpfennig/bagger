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

    /// <summary>Main-menu and pause-screen button that puts the page into full screen (not on a touch screen held upright).</summary>
    public const string Fullscreen = "menu.fullscreen";

    /// <summary>The same button while the page is in full screen: it leaves full screen.</summary>
    public const string ExitFullscreen = "menu.exitFullscreen";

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

    /// <summary>Label of the master volume slider.</summary>
    public const string MasterVolume = "settings.masterVolume";

    /// <summary>Label of the effects volume slider.</summary>
    public const string EffectsVolume = "settings.effectsVolume";

    /// <summary>A volume step; placeholder <c>{percent}</c> (a whole number), e.g. "80%" or "80 %".</summary>
    public const string VolumeValue = "settings.volumeValue";

    /// <summary>Label of the sound on/off choice.</summary>
    public const string Sound = "settings.sound";

    /// <summary>Option that turns a setting on (sound on).</summary>
    public const string On = "settings.on";

    /// <summary>Option that turns a setting off (sound off).</summary>
    public const string Off = "settings.off";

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

    /// <summary>Accessible name of the HUD with the machine's values.</summary>
    public const string HudLabel = "hud.label";

    /// <summary>HUD label of the current tool.</summary>
    public const string HudTool = "hud.tool";

    /// <summary>HUD label of the tool's fill.</summary>
    public const string HudFill = "hud.fill";

    /// <summary>The tool's fill; placeholder <c>{percent}</c> (a whole number).</summary>
    public const string HudFillValue = "hud.fillValue";

    /// <summary>HUD label of the ground speed.</summary>
    public const string HudSpeed = "hud.speed";

    /// <summary>HUD label of the camera view.</summary>
    public const string HudCamera = "hud.camera";

    /// <summary>The chase camera view.</summary>
    public const string CameraChase = "camera.chase";

    /// <summary>The cab camera view.</summary>
    public const string CameraCab = "camera.cab";

    /// <summary>Title and accessible name of the key help panel.</summary>
    public const string HelpTitle = "help.title";

    /// <summary>Key help group: driving.</summary>
    public const string HelpGroupDriving = "help.group.driving";

    /// <summary>Key help group: house and arm.</summary>
    public const string HelpGroupHouseArm = "help.group.houseArm";

    /// <summary>Key help group: the tool.</summary>
    public const string HelpGroupTool = "help.group.tool";

    /// <summary>Key help group: view and menus.</summary>
    public const string HelpGroupView = "help.group.view";

    /// <summary>Key help row: drive forward and backward.</summary>
    public const string HelpDrive = "help.action.drive";

    /// <summary>Key help row: turn the undercarriage.</summary>
    public const string HelpTurn = "help.action.turn";

    /// <summary>Key help row: swing the house.</summary>
    public const string HelpSwing = "help.action.swing";

    /// <summary>Key help row: raise and lower the boom.</summary>
    public const string HelpBoom = "help.action.boom";

    /// <summary>Key help row: pull the stick in and push it out.</summary>
    public const string HelpStick = "help.action.stick";

    /// <summary>Key help row: curl and dump the tool.</summary>
    public const string HelpToolCurlDump = "help.action.tool";

    /// <summary>Key help row: cycle the tools.</summary>
    public const string HelpChangeTool = "help.action.changeTool";

    /// <summary>Key help row: switch the camera view.</summary>
    public const string HelpCamera = "help.action.camera";

    /// <summary>Key help row: show or hide this panel.</summary>
    public const string HelpKeyHelp = "help.action.keyHelp";

    /// <summary>Key help row: open or close the garage.</summary>
    public const string HelpGarage = "help.action.garage";

    /// <summary>Key help row: pause the game.</summary>
    public const string HelpPause = "help.action.pause";

    /// <summary>Name of the space bar.</summary>
    public const string KeySpace = "key.space";

    /// <summary>Name of the escape key.</summary>
    public const string KeyEscape = "key.escape";

    /// <summary>Name of the enter key.</summary>
    public const string KeyEnter = "key.enter";

    /// <summary>Name of the tab key.</summary>
    public const string KeyTab = "key.tab";

    /// <summary>Name of the backspace key.</summary>
    public const string KeyBackspace = "key.backspace";

    /// <summary>Name of the delete key.</summary>
    public const string KeyDelete = "key.delete";

    /// <summary>Name of a shift key.</summary>
    public const string KeyShift = "key.shift";

    /// <summary>Name of a control key.</summary>
    public const string KeyControl = "key.control";

    /// <summary>Name of an alt key.</summary>
    public const string KeyAlt = "key.alt";

    /// <summary>A left-stick direction in the key help; <c>{direction}</c> is an arrow.</summary>
    public const string PadLeftStick = "pad.left-stick";

    /// <summary>A right-stick direction in the key help; <c>{direction}</c> is an arrow.</summary>
    public const string PadRightStick = "pad.right-stick";

    /// <summary>A D-pad direction in the key help; <c>{direction}</c> is an arrow.</summary>
    public const string PadDPad = "pad.dpad";

    /// <summary>Name of the gamepad's Back/View button.</summary>
    public const string PadBack = "pad.back";

    /// <summary>Name of the gamepad's Start/Menu button.</summary>
    public const string PadStart = "pad.start";

    /// <summary>Name of the gamepad's center (vendor) button.</summary>
    public const string PadHome = "pad.home";

    /// <summary>Touch control: the left joystick in Work mode (swing and stick).</summary>
    public const string TouchLeftStickWork = "touch.leftStick.work";

    /// <summary>Touch control: the left joystick in Drive mode (drive and steer).</summary>
    public const string TouchLeftStickDrive = "touch.leftStick.drive";

    /// <summary>Touch control: the right joystick (boom and tool).</summary>
    public const string TouchRightStick = "touch.rightStick";

    /// <summary>Touch control: the mode button while the left joystick works the arm.</summary>
    public const string TouchModeWork = "touch.mode.work";

    /// <summary>Touch control: the mode button while the left joystick drives.</summary>
    public const string TouchModeDrive = "touch.mode.drive";

    /// <summary>Touch control: the button that changes the tool.</summary>
    public const string TouchChangeTool = "touch.changeTool";

    /// <summary>Touch control: the button that switches the camera view.</summary>
    public const string TouchCamera = "touch.camera";

    /// <summary>Touch control: the button that opens the garage.</summary>
    public const string TouchGarage = "touch.garage";

    /// <summary>Touch control: the button that pauses the game.</summary>
    public const string TouchPause = "touch.pause";

    /// <summary>Title of the screen shown while a phone or tablet is held upright.</summary>
    public const string RotateTitle = "rotate.title";

    /// <summary>Explanation on the screen shown while a phone or tablet is held upright.</summary>
    public const string RotateText = "rotate.text";
}
