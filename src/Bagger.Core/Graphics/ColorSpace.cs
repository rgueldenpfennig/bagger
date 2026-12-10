using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// Conversions between sRGB-encoded colors (what palettes are written in and what the canvas shows) and linear RGB
/// (what light is computed in), with the exact piecewise sRGB transfer curve (IEC 61966-2-1). Every value is clamped
/// to [0, 1] first.
/// </summary>
public static class ColorSpace
{
    /// <summary>The encoded value below which the sRGB curve is a straight line.</summary>
    public const float SrgbKnee = 0.04045f;

    /// <summary>The linear value below which the sRGB curve is a straight line (<see cref="SrgbKnee"/> / 12.92).</summary>
    public const float LinearKnee = 0.0031308f;

    /// <summary>Decodes one sRGB channel to linear: c / 12.92 up to the knee, ((c + 0.055) / 1.055)^2.4 above.</summary>
    public static float SrgbToLinear(float srgb)
    {
        var c = Math.Clamp(srgb, 0f, 1f);
        return c <= SrgbKnee ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    /// <summary>Encodes one linear channel to sRGB: 12.92 l up to the knee, 1.055 l^(1/2.4) − 0.055 above.</summary>
    public static float LinearToSrgb(float linear)
    {
        var l = Math.Clamp(linear, 0f, 1f);
        return l <= LinearKnee ? l * 12.92f : (1.055f * MathF.Pow(l, 1f / 2.4f)) - 0.055f;
    }

    /// <summary>Decodes an sRGB color to linear RGB, channel by channel.</summary>
    public static Vector3 SrgbToLinear(Vector3 srgb) => new(SrgbToLinear(srgb.X), SrgbToLinear(srgb.Y), SrgbToLinear(srgb.Z));

    /// <summary>Encodes a linear RGB color to sRGB, channel by channel.</summary>
    public static Vector3 LinearToSrgb(Vector3 linear) => new(LinearToSrgb(linear.X), LinearToSrgb(linear.Y), LinearToSrgb(linear.Z));
}

/// <summary>
/// A color specified in sRGB (as picked by eye on a display), with its linear RGB value, which vertex colors carry
/// and light is multiplied with, converted once when the color is created.
/// </summary>
public readonly record struct SrgbColor
{
    /// <summary>Creates the color from its sRGB channels in 0..1.</summary>
    public SrgbColor(float red, float green, float blue)
    {
        Srgb = new Vector3(red, green, blue);
        Linear = ColorSpace.SrgbToLinear(Srgb);
    }

    /// <summary>The color as written, sRGB-encoded.</summary>
    public Vector3 Srgb { get; }

    /// <summary>The color in linear RGB.</summary>
    public Vector3 Linear { get; }
}
