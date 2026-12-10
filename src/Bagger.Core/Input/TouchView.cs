using System.Text.Json;
using System.Text.Json.Serialization;
using Bagger.Core.Localization;

namespace Bagger.Core.Input;

/// <summary>
/// What the touch controls show from frame to frame, in plain numbers so the host updates them without JSON: whether they
/// are shown, where the knobs are and which controls a finger holds. Compared by value, so the host is only called when
/// something changed.
/// </summary>
/// <param name="Visible">Whether the touch controls are shown.</param>
/// <param name="LeftX">The left knob's horizontal offset in units of the joystick's radius (right is +).</param>
/// <param name="LeftY">The left knob's vertical offset in units of the joystick's radius (down is +).</param>
/// <param name="RightX">The right knob's horizontal offset.</param>
/// <param name="RightY">The right knob's vertical offset.</param>
/// <param name="ActiveControls">The controls a finger holds, one bit per <see cref="TouchControlId"/>.</param>
public readonly record struct TouchView(bool Visible, float LeftX, float LeftY, float RightX, float RightY, int ActiveControls)
{
    /// <summary>The view of <paramref name="controls"/>, shown or not.</summary>
    public static TouchView Of(TouchControls controls, bool visible)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return !visible ? default
            : new(true, controls.LeftKnob.X, controls.LeftKnob.Y, controls.RightKnob.X, controls.RightKnob.Y, controls.ActiveControls);
    }
}

/// <summary>
/// The touch controls' layout and labels for <c>touch.js</c>: where each control sits (CSS pixels from the viewport's top
/// left corner) and what it says in the player's language. It changes only with the viewport, the language and the
/// <see cref="TouchMode"/>.
/// </summary>
/// <param name="Mode">The mode: <c>"work"</c> or <c>"drive"</c>.</param>
/// <param name="Controls">Every control.</param>
public sealed record TouchLayoutView(string Mode, IReadOnlyList<TouchControlView> Controls)
{
    /// <summary>The view of <paramref name="layout"/> in <paramref name="mode"/>, labeled in the language of <paramref name="text"/>.</summary>
    public static TouchLayoutView Create(TouchLayout layout, TouchMode mode, Translations text)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(text);
        return new(
            mode == TouchMode.Drive ? "drive" : "work",
            [.. layout.Controls.Select(control => new TouchControlView(
                IdOf(control.Id),
                control.IsJoystick,
                control.X,
                control.Y,
                control.Width,
                control.Height,
                text[LabelKey(control.Id, mode)],
                1 << (int)control.Id))]);
    }

    /// <summary>The control's id in the page (<c>data-testid="touch-&lt;id&gt;"</c>), e.g. <c>"left-stick"</c>.</summary>
    public static string IdOf(TouchControlId id) => id switch
    {
        TouchControlId.LeftStick => "left-stick",
        TouchControlId.RightStick => "right-stick",
        TouchControlId.Mode => "mode",
        TouchControlId.ChangeTool => "change-tool",
        TouchControlId.Camera => "camera",
        TouchControlId.Garage => "garage",
        _ => "pause",
    };

    // The left joystick's label says what it does in the mode; the mode button shows the current mode.
    private static string LabelKey(TouchControlId id, TouchMode mode) => id switch
    {
        TouchControlId.LeftStick => mode == TouchMode.Drive ? TextKeys.TouchLeftStickDrive : TextKeys.TouchLeftStickWork,
        TouchControlId.RightStick => TextKeys.TouchRightStick,
        TouchControlId.Mode => mode == TouchMode.Drive ? TextKeys.TouchModeDrive : TextKeys.TouchModeWork,
        TouchControlId.ChangeTool => TextKeys.TouchChangeTool,
        TouchControlId.Camera => TextKeys.TouchCamera,
        TouchControlId.Garage => TextKeys.TouchGarage,
        _ => TextKeys.TouchPause,
    };
}

/// <summary>One control of a <see cref="TouchLayoutView"/>.</summary>
/// <param name="Id">The control's id in the page, e.g. <c>"left-stick"</c>.</param>
/// <param name="Joystick">Whether it is a joystick (round, with a knob) rather than a button.</param>
/// <param name="X">Left edge in CSS pixels.</param>
/// <param name="Y">Top edge in CSS pixels.</param>
/// <param name="Width">Width in CSS pixels.</param>
/// <param name="Height">Height in CSS pixels.</param>
/// <param name="Label">What it says.</param>
/// <param name="Bit">Its bit in <see cref="TouchView.ActiveControls"/>.</param>
public sealed record TouchControlView(string Id, bool Joystick, float X, float Y, float Width, float Height, string Label, int Bit);

/// <summary>Trim-safe (source-generated) JSON for <see cref="TouchLayoutView"/>, the contract with <c>touch.js</c>.</summary>
public static class TouchJson
{
    /// <summary>Serializes the layout using camelCase property names.</summary>
    public static string Serialize(TouchLayoutView layout) =>
        JsonSerializer.Serialize(layout, TouchJsonContext.Default.TouchLayoutView);

    /// <summary>Deserializes JSON produced by <see cref="Serialize"/>.</summary>
    public static TouchLayoutView Deserialize(string json) =>
        JsonSerializer.Deserialize(json, TouchJsonContext.Default.TouchLayoutView)
        ?? throw new JsonException("Touch layout JSON was null.");
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TouchLayoutView))]
internal sealed partial class TouchJsonContext : JsonSerializerContext;
