using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>A perspective camera looking from <see cref="Position"/> at <see cref="Target"/>.</summary>
/// <param name="Position">Eye position in world space (meters).</param>
/// <param name="Target">Point the camera looks at; must differ from <paramref name="Position"/>.</param>
/// <param name="FieldOfViewY">Vertical field of view in radians.</param>
/// <param name="NearPlane">Distance to the near clipping plane.</param>
/// <param name="FarPlane">Distance to the far clipping plane.</param>
public sealed record Camera(Vector3 Position, Vector3 Target, float FieldOfViewY, float NearPlane, float FarPlane)
{
    /// <summary>World up direction used to orient the view (default +Y).</summary>
    public Vector3 Up { get; init; } = Vector3.UnitY;

    /// <summary>World → view transform (right-handed; the target ends up on −Z).</summary>
    public Matrix4x4 ViewMatrix => Matrix4x4.CreateLookAt(Position, Target, Up);

    /// <summary>View → clip transform for the given aspect ratio, depth mapped to [−1, 1] (WebGL).</summary>
    public Matrix4x4 GetProjectionMatrix(float aspectRatio) =>
        GlProjection.PerspectiveFieldOfView(FieldOfViewY, aspectRatio, NearPlane, FarPlane);

    /// <summary>
    /// Aspect ratio of a drawing buffer (<paramref name="width"/> / <paramref name="height"/>). Degenerate
    /// sizes (e.g. a collapsed canvas) fall back to 1 so a projection can always be built.
    /// </summary>
    public static float AspectRatio(int width, int height) =>
        width > 0 && height > 0 ? (float)width / height : 1f;
}
