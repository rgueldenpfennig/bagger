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

    /// <summary>
    /// Creates a right-handed orthographic projection with depth mapped to [−1, 1]: the view-space box
    /// x ∈ [<paramref name="left"/>, <paramref name="right"/>], y ∈ [<paramref name="bottom"/>, <paramref name="top"/>],
    /// z ∈ [−<paramref name="farPlane"/>, −<paramref name="nearPlane"/>] becomes the NDC cube.
    /// </summary>
    /// <param name="left">View-space x of the left edge.</param>
    /// <param name="right">View-space x of the right edge; greater than <paramref name="left"/>.</param>
    /// <param name="bottom">View-space y of the bottom edge.</param>
    /// <param name="top">View-space y of the top edge; greater than <paramref name="bottom"/>.</param>
    /// <param name="nearPlane">Distance to the near plane along −Z (may be negative: behind the eye).</param>
    /// <param name="farPlane">Distance to the far plane along −Z; greater than <paramref name="nearPlane"/>.</param>
    public static Matrix4x4 Orthographic(float left, float right, float bottom, float top, float nearPlane, float farPlane)
    {
        RequireRange(left, right, nameof(right));
        RequireRange(bottom, top, nameof(top));
        RequireRange(nearPlane, farPlane, nameof(farPlane));
        var width = right - left;
        var height = top - bottom;
        var depth = farPlane - nearPlane;
        return new Matrix4x4(
            2 / width, 0, 0, 0,
            0, 2 / height, 0, 0,
            0, 0, -2 / depth, 0,
            -(right + left) / width, -(top + bottom) / height, -(farPlane + nearPlane) / depth, 1);
    }

    // Both ends finite and the range non-empty, so the matrix has no infinities or division by zero.
    private static void RequireRange(float low, float high, string paramName)
    {
        if (!float.IsFinite(low) || !float.IsFinite(high) || !(high > low) || !float.IsFinite(high - low))
        {
            throw new ArgumentOutOfRangeException(paramName, high, $"Must be finite and greater than {low}.");
        }
    }
}
