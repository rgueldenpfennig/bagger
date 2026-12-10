using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// One frame's shadow map, as the backend renders and samples it: the light's view and orthographic projection,
/// the map's resolution and the biases in the units the shader uses. Made by <see cref="ShadowProjection.Fit"/>.
/// </summary>
public readonly record struct ShadowPass
{
    /// <summary>Creates a shadow pass; prefer <see cref="ShadowProjection.Fit"/>.</summary>
    /// <param name="view">World → light view (rotation only: looks along the light direction).</param>
    /// <param name="projection">Light view → clip: orthographic, depth mapped to [−1, 1].</param>
    /// <param name="resolution">Edge length of the square map in texels.</param>
    /// <param name="size">Edge length of the area the map covers, in meters.</param>
    /// <param name="depthRange">Distance between the near and far plane in meters.</param>
    /// <param name="settings">The settings the biases come from.</param>
    public ShadowPass(in Matrix4x4 view, in Matrix4x4 projection, int resolution, float size, float depthRange, in ShadowSettings settings)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(resolution);
        if (!(size > 0) || !(depthRange > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(size), "Size and depth range must be positive.");
        }

        View = view;
        Projection = projection;
        Resolution = resolution;
        Size = size;
        DepthRange = depthRange;
        DepthBias = settings.DepthBias / depthRange;
        NormalOffset = settings.NormalOffset * TexelSize;
    }

    /// <summary>World → light view.</summary>
    public Matrix4x4 View { get; }

    /// <summary>Light view → clip (orthographic, depth in [−1, 1]).</summary>
    public Matrix4x4 Projection { get; }

    /// <summary>World → light clip space: <see cref="View"/> × <see cref="Projection"/>.</summary>
    public Matrix4x4 ViewProjection => View * Projection;

    /// <summary>Edge length of the square shadow map in texels.</summary>
    public int Resolution { get; }

    /// <summary>Edge length of the square area the map covers, in meters (perpendicular to the light).</summary>
    public float Size { get; }

    /// <summary>Edge length of one texel in meters.</summary>
    public float TexelSize => Size / Resolution;

    /// <summary>Distance between the near and far plane, in meters.</summary>
    public float DepthRange { get; }

    /// <summary>Constant depth bias in depth-buffer units (0..1 over <see cref="DepthRange"/>).</summary>
    public float DepthBias { get; }

    /// <summary>Normal offset in meters at a grazing angle (the shader scales it by 1 − n·l).</summary>
    public float NormalOffset { get; }

    /// <summary>
    /// Where <paramref name="world"/> lands in the shadow map: x and y are texture coordinates (0..1 inside the map),
    /// z is the depth-buffer value (0 at the near plane, 1 at the far plane).
    /// </summary>
    public Vector3 ToShadowMap(Vector3 world)
    {
        var clip = Vector4.Transform(new Vector4(world, 1), ViewProjection);
        return (new Vector3(clip.X, clip.Y, clip.Z) / clip.W * 0.5f) + new Vector3(0.5f);
    }
}
