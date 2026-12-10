namespace Bagger.Core.Graphics;

/// <summary>
/// How the sun's shadow map is rendered. The light direction comes from <see cref="SceneLighting"/>; together they
/// are plain inputs set from Core, so shadows stay deterministic.
/// </summary>
public readonly record struct ShadowSettings
{
    /// <summary>Smallest allowed <see cref="Resolution"/>.</summary>
    public const int MinResolution = 64;

    /// <summary>Largest allowed <see cref="Resolution"/> (every WebGL2 implementation supports 4096² textures).</summary>
    public const int MaxResolution = 4096;

    /// <summary>
    /// The defaults: shadows on, a 1024 × 1024 map, 1 cm of constant depth bias and a normal offset of 1.5 texels.
    /// </summary>
    public static ShadowSettings Default { get; } = new(enabled: true, resolution: 1024, depthBias: 0.01f, normalOffset: 1.5f);

    /// <summary>Creates shadow settings.</summary>
    /// <param name="enabled">Whether the shadow pass runs at all.</param>
    /// <param name="resolution">Edge length of the square shadow map in texels, in [<see cref="MinResolution"/>, <see cref="MaxResolution"/>].</param>
    /// <param name="depthBias">Constant depth bias in meters along the light direction; finite and not negative.</param>
    /// <param name="normalOffset">
    /// How far a receiver is pushed along its normal before it is looked up, in shadow-map texels at a grazing angle
    /// (scaled by 1 − n·l, so faces turned to the light move less); finite and not negative.
    /// </param>
    public ShadowSettings(bool enabled, int resolution, float depthBias, float normalOffset)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(resolution, MinResolution);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(resolution, MaxResolution);
        RequireNonNegative(depthBias, nameof(depthBias));
        RequireNonNegative(normalOffset, nameof(normalOffset));
        Enabled = enabled;
        Resolution = resolution;
        DepthBias = depthBias;
        NormalOffset = normalOffset;
    }

    /// <summary>Whether the shadow pass runs. When false, frames are drawn without shadows.</summary>
    public bool Enabled { get; }

    /// <summary>Edge length of the square shadow map in texels.</summary>
    public int Resolution { get; }

    /// <summary>Constant depth bias in meters along the light direction.</summary>
    public float DepthBias { get; }

    /// <summary>Normal offset in shadow-map texels (scaled by 1 − n·l in the shader).</summary>
    public float NormalOffset { get; }

    private static void RequireNonNegative(float value, string paramName)
    {
        if (!(value >= 0) || !float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Must be finite and not negative.");
        }
    }
}
