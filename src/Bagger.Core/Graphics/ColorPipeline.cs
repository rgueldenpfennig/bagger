using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// The display end of the color pipeline, mirrored by the end of the fragment shader (<c>wwwroot/webgl.js</c>):
/// light is computed in linear RGB without an upper bound, then tone-mapped into [0, 1) with the highlight compression of
/// Khronos PBR Neutral (<see cref="ToneMap"/>), then encoded to sRGB (<see cref="ColorSpace.LinearToSrgb(Vector3)"/>) for the
/// canvas. There is no offscreen pass: the default framebuffer cannot be sRGB, and float render targets are not
/// available everywhere, so each fragment does this as its last step.
/// </summary>
public static class ColorPipeline
{
    /// <summary>Up to this peak channel value colors pass the tone map unchanged; above it, they are compressed.</summary>
    public const float StartCompression = 0.76f;

    /// <summary>How strongly compressed highlights are pulled toward white.</summary>
    public const float Desaturation = 0.15f;

    /// <summary>
    /// The highlight compression of the Khronos PBR Neutral tone map
    /// (https://github.com/KhronosGroup/ToneMapping/tree/main/PBR_Neutral), without its toe. Colors whose brightest
    /// channel stays below <see cref="StartCompression"/> pass unchanged, so the palette keeps its hue and saturation;
    /// brighter ones roll off smoothly (C1-continuous) toward 1 and are desaturated toward white, so highlights do not
    /// clip. It maps 0 to 0, is monotonic and never reaches 1. Negative input is treated as 0.
    /// </summary>
    /// <remarks>
    /// The full operator first subtracts up to 0.04 from every channel: the 4 % Fresnel reflection that physically based
    /// materials add to every surface. This renderer adds no specular light, so that offset would only crush dark
    /// materials (tracks, tires, pins) to black and oversaturate shadows; it is left out.
    /// </remarks>
    public static Vector3 ToneMap(Vector3 linear)
    {
        var color = Vector3.Max(linear, Vector3.Zero);
        var peak = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
        if (peak < StartCompression)
        {
            return color;
        }

        const float Range = 1f - StartCompression;
        var newPeak = 1f - (Range * Range / (peak + Range - StartCompression));
        color *= newPeak / peak;
        var g = 1f - (1f / ((Desaturation * (peak - newPeak)) + 1f));
        return Vector3.Lerp(color, new Vector3(newPeak), g);
    }

    /// <summary>What the canvas shows for a linear (unbounded) color: <see cref="ToneMap"/>, then sRGB encoding.</summary>
    public static Vector3 ToDisplay(Vector3 linear) => ColorSpace.LinearToSrgb(ToneMap(linear));

    /// <summary><see cref="ToDisplay(Vector3)"/> for RGB; alpha stays as it is.</summary>
    public static Vector4 ToDisplay(Vector4 linear) => new(ToDisplay(new Vector3(linear.X, linear.Y, linear.Z)), linear.W);
}
