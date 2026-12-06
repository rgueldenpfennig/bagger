using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// OpenGL/WebGL-style projection matrices. Unlike <see cref="Matrix4x4.CreatePerspectiveFieldOfView"/>,
/// which maps depth to [0, 1] (Direct3D), these map the near plane to −1 and the far plane to +1 in NDC,
/// as WebGL clip space requires. Right-handed (camera looks down −Z), row-vector convention.
/// </summary>
public static class GlProjection
{
    /// <summary>Creates a right-handed perspective projection with depth mapped to [−1, 1].</summary>
    /// <param name="fieldOfViewY">Vertical field of view in radians, in (0, π).</param>
    /// <param name="aspectRatio">Viewport width divided by height; positive.</param>
    /// <param name="nearPlane">Distance to the near plane; positive.</param>
    /// <param name="farPlane">Distance to the far plane; greater than <paramref name="nearPlane"/>.</param>
    public static Matrix4x4 PerspectiveFieldOfView(float fieldOfViewY, float aspectRatio, float nearPlane, float farPlane)
    {
        if (!(fieldOfViewY > 0 && fieldOfViewY < MathF.PI))
        {
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewY), fieldOfViewY, "Must be in (0, π).");
        }

        if (!(aspectRatio > 0) || float.IsInfinity(aspectRatio))
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), aspectRatio, "Must be positive and finite.");
        }

        if (!(nearPlane > 0) || float.IsInfinity(nearPlane))
        {
            throw new ArgumentOutOfRangeException(nameof(nearPlane), nearPlane, "Must be positive and finite.");
        }

        if (!(farPlane > nearPlane) || float.IsInfinity(farPlane))
        {
            throw new ArgumentOutOfRangeException(nameof(farPlane), farPlane, "Must be finite and greater than the near plane.");
        }

        var yScale = 1f / MathF.Tan(fieldOfViewY / 2);
        var range = nearPlane - farPlane;
        return new Matrix4x4(
            yScale / aspectRatio, 0, 0, 0,
            0, yScale, 0, 0,
            0, 0, (farPlane + nearPlane) / range, -1,
            0, 0, 2 * farPlane * nearPlane / range, 0);
    }
}
