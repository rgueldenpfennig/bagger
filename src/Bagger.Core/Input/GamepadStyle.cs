namespace Bagger.Core.Input;

/// <summary>
/// Which names a gamepad prints on its buttons. Every pad with the standard mapping has the same buttons in the same
/// places, but a PlayStation pad's bottom face button is ✕ where an Xbox pad's is A; the key help names the buttons
/// the player actually sees.
/// </summary>
public enum GamepadStyle
{
    /// <summary>Xbox names (A, B, X, Y, LB, RT, …), the default for every other pad.</summary>
    Standard,

    /// <summary>PlayStation names (✕, ○, □, △, L1, R2, Create, Options, …) for Sony pads such as the DualSense.</summary>
    PlayStation,
}

/// <summary>Recognizes a pad's <see cref="GamepadStyle"/> from its browser id (<c>Gamepad.id</c>).</summary>
public static class GamepadStyles
{
    // Sony's USB vendor id, as browsers put it in the id: Chromium "… (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)",
    // Firefox "054c-0ce6-DualSense Wireless Controller"; Safari gives only the product name.
    private static readonly string[] SonyMarkers = ["054c", "dualsense", "dualshock", "playstation"];

    /// <summary>
    /// The style of the pad with browser id <paramref name="id"/>: <see cref="GamepadStyle.PlayStation"/> when the id
    /// names Sony's vendor id or a PlayStation pad, otherwise (also for null or empty) <see cref="GamepadStyle.Standard"/>.
    /// </summary>
    public static GamepadStyle FromId(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return GamepadStyle.Standard;
        }

        foreach (var marker in SonyMarkers)
        {
            if (id.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return GamepadStyle.PlayStation;
            }
        }

        return GamepadStyle.Standard;
    }
}
