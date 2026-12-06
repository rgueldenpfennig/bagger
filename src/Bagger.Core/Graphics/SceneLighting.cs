using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>One directional light (e.g. the sun) plus ambient light; colors are linear RGB.</summary>
public readonly record struct SceneLighting
{
    /// <summary>Creates lighting; <paramref name="lightDirection"/> is normalized.</summary>
    /// <param name="lightDirection">Direction the light travels (from the light into the scene); non-zero.</param>
    /// <param name="lightColor">Diffuse color/intensity of the directional light.</param>
    /// <param name="ambientColor">Color/intensity added to every surface regardless of orientation.</param>
    public SceneLighting(Vector3 lightDirection, Vector3 lightColor, Vector3 ambientColor)
    {
        if (!(lightDirection.LengthSquared() > 1e-12f) || !float.IsFinite(lightDirection.LengthSquared()))
        {
            throw new ArgumentOutOfRangeException(nameof(lightDirection), lightDirection, "Must be a finite, non-zero vector.");
        }

        LightDirection = Vector3.Normalize(lightDirection);
        LightColor = lightColor;
        AmbientColor = ambientColor;
    }

    /// <summary>Unit direction the light travels.</summary>
    public Vector3 LightDirection { get; }

    /// <summary>Diffuse color of the directional light.</summary>
    public Vector3 LightColor { get; }

    /// <summary>Ambient color.</summary>
    public Vector3 AmbientColor { get; }

    /// <summary>
    /// The Lambert lighting factor the shader applies to a vertex color for a surface with unit
    /// <paramref name="normal"/>: ambient + light · max(0, n · −direction).
    /// </summary>
    public Vector3 Shade(Vector3 normal) =>
        AmbientColor + (LightColor * MathF.Max(0, Vector3.Dot(normal, -LightDirection)));
}
