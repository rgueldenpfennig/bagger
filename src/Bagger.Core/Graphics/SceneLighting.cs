using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// One directional light (e.g. the sun) plus hemispheric ambient light: a sky color from above and a darker
/// ground bounce from below, blended by the surface's world-space normal. Colors are linear RGB.
/// </summary>
public readonly record struct SceneLighting
{
    /// <summary>Creates lighting; <paramref name="lightDirection"/> is normalized.</summary>
    /// <param name="lightDirection">Direction the light travels (from the light into the scene); non-zero.</param>
    /// <param name="lightColor">Diffuse color/intensity of the directional light.</param>
    /// <param name="skyColor">Ambient color/intensity of surfaces facing straight up.</param>
    /// <param name="groundColor">Ambient color/intensity of surfaces facing straight down (light bounced off the ground).</param>
    public SceneLighting(Vector3 lightDirection, Vector3 lightColor, Vector3 skyColor, Vector3 groundColor)
    {
        if (!(lightDirection.LengthSquared() > 1e-12f) || !float.IsFinite(lightDirection.LengthSquared()))
        {
            throw new ArgumentOutOfRangeException(nameof(lightDirection), lightDirection, "Must be a finite, non-zero vector.");
        }

        LightDirection = Vector3.Normalize(lightDirection);
        LightColor = lightColor;
        SkyColor = skyColor;
        GroundColor = groundColor;
    }

    /// <summary>Unit direction the light travels.</summary>
    public Vector3 LightDirection { get; }

    /// <summary>Diffuse color of the directional light.</summary>
    public Vector3 LightColor { get; }

    /// <summary>Ambient color from above (normal pointing up).</summary>
    public Vector3 SkyColor { get; }

    /// <summary>Ambient color from below (normal pointing down).</summary>
    public Vector3 GroundColor { get; }

    /// <summary>
    /// The hemispheric ambient color for a surface with unit world-space <paramref name="normal"/>: ground color
    /// blended toward sky color by (n.y + 1) / 2, so horizontal normals get the midpoint.
    /// </summary>
    public Vector3 Ambient(Vector3 normal) => Vector3.Lerp(GroundColor, SkyColor, (normal.Y + 1) / 2);

    /// <summary>
    /// The lighting factor the shader applies to a vertex color for a surface with unit world-space
    /// <paramref name="normal"/>: <see cref="Ambient"/> + light · max(0, n · −direction).
    /// </summary>
    public Vector3 Shade(Vector3 normal) => Shade(normal, lit: 1);

    /// <summary>
    /// The lighting factor for a surface that the directional light reaches only partly: <paramref name="lit"/> is
    /// the fraction the shadow map lets through (0 in full shadow, 1 in full light). Shadows dim only the
    /// directional part; the ambient light stays.
    /// </summary>
    public Vector3 Shade(Vector3 normal, float lit) =>
        Ambient(normal) + (LightColor * MathF.Max(0, Vector3.Dot(normal, -LightDirection)) * Math.Clamp(lit, 0, 1));
}
