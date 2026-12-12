using System.Numerics;
using Bagger.Core;
using Bagger.Core.Graphics;

namespace Bagger.E2E;

/// <summary>
/// The color the canvas shows for a surface, predicted in Bagger.Core the way the fragment shader computes it: the
/// palette color in linear RGB, lit by <see cref="SceneLighting.Shade(Vector3, float)"/>, then
/// <see cref="ColorPipeline.ToDisplay(Vector3)"/> (tone map and sRGB encoding).
/// </summary>
internal static class PixelPrediction
{
    /// <summary>The scene's default lighting.</summary>
    public static SceneLighting Lighting { get; } = new GameScene().Lighting;

    /// <summary>
    /// The RGBA bytes of a flat face of <paramref name="color"/> with unit world-space <paramref name="normal"/>, which
    /// receives the fraction <paramref name="lit"/> of the sun.
    /// </summary>
    public static int[] Lit(SrgbColor color, Vector3 normal, float lit = 1) => Lit(Lighting, color, normal, lit);

    /// <summary><see cref="Lit(SrgbColor, Vector3, float)"/> under <paramref name="lighting"/>.</summary>
    public static int[] Lit(SceneLighting lighting, SrgbColor color, Vector3 normal, float lit = 1) =>
        Bytes(ColorPipeline.ToDisplay(color.Linear * lighting.Shade(normal, lit)));

    /// <summary>A display color (0..1 per channel) as RGBA bytes.</summary>
    public static int[] Bytes(Vector3 display) =>
        [(int)Math.Round(display.X * 255), (int)Math.Round(display.Y * 255), (int)Math.Round(display.Z * 255), 255];
}
