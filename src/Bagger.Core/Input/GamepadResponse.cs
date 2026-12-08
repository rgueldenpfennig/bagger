using System.Numerics;

namespace Bagger.Core.Input;

/// <summary>
/// How raw gamepad values become control values: a radial dead zone for the sticks and a small dead zone for the
/// analog triggers, both rescaled so the usable travel still reaches the full range. Pure functions.
/// </summary>
public static class GamepadResponse
{
    /// <summary>The default stick dead zone: worn sticks rest within this radius.</summary>
    public const float DefaultStickDeadZone = 0.15f;

    /// <summary>The default trigger dead zone: triggers rest within this value.</summary>
    public const float DefaultTriggerDeadZone = 0.05f;

    /// <summary>
    /// Applies a radial dead zone to <paramref name="stick"/>: inside the circle of radius <paramref name="deadZone"/>
    /// it gives zero; outside, the deflection is rescaled from the dead zone's edge (0) to full deflection (1), keeping
    /// the direction. Each component stays in [−1, 1].
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="deadZone"/> is not in [0, 1).</exception>
    public static Vector2 RadialDeadZone(Vector2 stick, float deadZone = DefaultStickDeadZone)
    {
        CheckDeadZone(deadZone);
        var magnitude = stick.Length();
        if (!(magnitude > deadZone))
        {
            return Vector2.Zero;
        }

        var scaled = MathF.Min(1f, (magnitude - deadZone) / (1f - deadZone));
        var result = stick / magnitude * scaled;
        return Vector2.Clamp(result, -Vector2.One, Vector2.One);
    }

    /// <summary>
    /// The response of an analog trigger: zero up to <paramref name="deadZone"/>, then rising linearly to 1 at full
    /// travel. Values outside [0, 1] are clamped; NaN gives zero.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="deadZone"/> is not in [0, 1).</exception>
    public static float Trigger(float value, float deadZone = DefaultTriggerDeadZone)
    {
        CheckDeadZone(deadZone);
        return !(value > deadZone) ? 0f : MathF.Min(1f, (value - deadZone) / (1f - deadZone));
    }

    private static void CheckDeadZone(float deadZone)
    {
        if (!(deadZone >= 0f && deadZone < 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(deadZone), deadZone, "A dead zone must be in [0, 1).");
        }
    }
}
