using Bagger.Core.Graphics;

namespace Bagger.Core.Diagnostics;

/// <summary>
/// The active camera as seen by browser tests (part of <see cref="EngineSnapshot"/>), enough to rebuild its matrices
/// with <see cref="ToCamera"/> and find where a world point appears on the canvas.
/// </summary>
/// <param name="Position">Eye position in world space (meters).</param>
/// <param name="Target">The point the camera looks at.</param>
/// <param name="FieldOfViewY">Vertical field of view in radians.</param>
/// <param name="NearPlane">Distance to the near clipping plane.</param>
/// <param name="FarPlane">Distance to the far clipping plane.</param>
public sealed record CameraSnapshot(Point3 Position, Point3 Target, float FieldOfViewY, float NearPlane, float FarPlane)
{
    /// <summary>Copies <paramref name="camera"/>.</summary>
    public static CameraSnapshot From(Camera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        return new(Point3.From(camera.Position), Point3.From(camera.Target), camera.FieldOfViewY, camera.NearPlane, camera.FarPlane);
    }

    /// <summary>The camera this snapshot was taken of (up is +Y, as for every game camera).</summary>
    public Camera ToCamera() => new(Position.ToVector3(), Target.ToVector3(), FieldOfViewY, NearPlane, FarPlane);
}

/// <summary>The sun's shadow map of the last rendered frame (part of <see cref="EngineSnapshot"/>).</summary>
/// <param name="Resolution">Edge length of the square map in texels.</param>
/// <param name="Size">Edge length of the square area it covers, in meters.</param>
public sealed record ShadowSnapshot(int Resolution, float Size)
{
    /// <summary>Copies the parts of <paramref name="pass"/> tests look at.</summary>
    public static ShadowSnapshot From(in ShadowPass pass) => new(pass.Resolution, pass.Size);
}
