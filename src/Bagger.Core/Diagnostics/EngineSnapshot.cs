using Bagger.Core.Audio;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Simulation;
using Bagger.Core.States;

namespace Bagger.Core.Diagnostics;

/// <summary>Read-only engine state, exposed to browser tests via <c>window.bagger.getState()</c>.</summary>
/// <param name="Tick">Simulation steps executed.</param>
/// <param name="Frame">Frames rendered.</param>
/// <param name="Width">Drawing-buffer width in device pixels.</param>
/// <param name="Height">Drawing-buffer height in device pixels.</param>
/// <param name="HeldKeys">Keys currently held (<c>KeyboardEvent.code</c>), sorted ordinally.</param>
/// <param name="DrawCalls">Draw calls issued in the last rendered frame.</param>
/// <param name="Triangles">Triangles drawn in the last rendered frame.</param>
public sealed record EngineSnapshot(
    long Tick,
    long Frame,
    int Width,
    int Height,
    IReadOnlyList<string> HeldKeys,
    int DrawCalls,
    int Triangles)
{
    /// <summary>Current top-level game state.</summary>
    public GameState GameState { get; init; }

    /// <summary>Ids of the open screens, bottom to top.</summary>
    public IReadOnlyList<string> Screens { get; init; } = [];

    /// <summary>Id of the focused item on the top screen, or null when no screen (or no enabled item) is open.</summary>
    public string? FocusedItem { get; init; }

    /// <summary>Whether the frame-rate readout is shown.</summary>
    public bool ShowFrameRate { get; init; }

    /// <summary>Rendered frames per second, measured whether or not the readout is shown.</summary>
    public double FramesPerSecond { get; init; }

    /// <summary>Display language code, e.g. <c>"de"</c>.</summary>
    public string Language { get; init; } = Translations.FallbackLanguage;

    /// <summary>The unit system quantities are shown in.</summary>
    public UnitSystem UnitSystem { get; init; }

    /// <summary>Whether the garage menu is open (also while another screen covers it).</summary>
    public bool MenuOpen { get; init; }

    /// <summary>The excavator, or null when the game has none.</summary>
    public ExcavatorSnapshot? Excavator { get; init; }

    /// <summary>The active camera view, or null when the game has no excavator scene.</summary>
    public CameraMode? CameraMode { get; init; }

    /// <summary>The active camera's pose and lens, or null when the game has no excavator scene.</summary>
    public CameraSnapshot? Camera { get; init; }

    /// <summary>The sun's shadow map of the last rendered frame, or null when nothing was rendered with shadows.</summary>
    public ShadowSnapshot? Shadow { get; init; }

    /// <summary>The game's version as the main menu shows it, e.g. <c>"0.2.0"</c> or <c>"0.3.0-dev+abc1234"</c>.</summary>
    public string Version { get; init; } = BuildVersion.Unknown;

    /// <summary>The loaded level's id (e.g. <c>"test-slope"</c>), or null when the game has no level.</summary>
    public string? Level { get; init; }

    /// <summary>The volume of all soil in m³, or null when the game has no soil.</summary>
    public double? SoilVolume { get; init; }

    /// <summary>Soil in the excavator's tool in m³, or null when the game has no excavator.</summary>
    public double? ToolFill { get; init; }

    /// <summary>The capacity of the excavator's tool in m³, or null when the game has no excavator.</summary>
    public double? ToolCapacity { get; init; }

    /// <summary>
    /// How deep the excavator's tool is in the soil in meters (0 above the soil), or null when the game has no excavator.
    /// </summary>
    public float? ToolDepth { get; init; }

    /// <summary>Whether the excavator's tool cut soil in the last tick.</summary>
    public bool IsCutting { get; init; }

    /// <summary>
    /// The share of its speed that the soil leaves the slowest of boom, stick and tool (see
    /// <c>Excavator.DigResistance</c>): 1 when nothing cuts, lower while a joint pushes a cut; null when the game has no
    /// excavator.
    /// </summary>
    public float? DigResistance { get; init; }

    /// <summary>Soil chunk meshes built in the last rendered frame; 0 while the soil does not change.</summary>
    public int ChunksRebuiltLastFrame { get; init; }

    /// <summary>The last delivered game events (at most 32), oldest first; empty when the game has no world.</summary>
    public IReadOnlyList<EventRecord> RecentEvents { get; init; } = [];

    /// <summary>Whether the key help panel is shown.</summary>
    public bool KeyHelpVisible { get; init; }

    /// <summary>The sound output; <see cref="AudioState.Unavailable"/> when the game has no audio device.</summary>
    public AudioSnapshot Audio { get; init; } = AudioSnapshot.Unavailable;

    /// <summary>The device that last produced input; the key help shows its bindings.</summary>
    public InputDevice ActiveInputDevice { get; init; }

    /// <summary>Whether a gamepad with the standard mapping is connected.</summary>
    public bool GamepadConnected { get; init; }

    /// <summary>Which button names the gamepad shows in the key help.</summary>
    public GamepadStyle GamepadStyle { get; init; }

    /// <summary>Whether the on-screen touch controls are shown.</summary>
    public bool TouchControlsVisible { get; init; }

    /// <summary>What the left touch joystick does: <c>"work"</c> (swing and stick) or <c>"drive"</c>.</summary>
    public TouchMode TouchMode { get; init; }

    /// <summary>Drawing-buffer pixels per CSS pixel: the device's pixel ratio, capped (see <see cref="Graphics.PixelRatio"/>).</summary>
    public double PixelRatio { get; init; } = 1;

    /// <summary>Whether the browser supports full screen and the page is in it.</summary>
    public DisplaySnapshot Display { get; init; } = DisplaySnapshot.Windowed;
}
