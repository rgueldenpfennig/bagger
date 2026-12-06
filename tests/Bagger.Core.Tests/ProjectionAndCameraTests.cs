using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ProjectionAndCameraTests
{
    private const float Fov = MathF.PI / 3;

    [TestMethod]
    public void Perspective_MapsNearToMinusOneAndFarToPlusOne()
    {
        var projection = GlProjection.PerspectiveFieldOfView(Fov, 1.5f, 0.5f, 100f);

        Assert.AreEqual(-1f, NdcDepth(new Vector3(0, 0, -0.5f), projection), 1e-5f);
        Assert.AreEqual(1f, NdcDepth(new Vector3(0, 0, -100f), projection), 1e-5f);
        Assert.AreEqual(1f, NdcDepth(new Vector3(3, -2, -100f), projection), 1e-5f);
    }

    [TestMethod]
    public void Perspective_DiffersFromDirect3DStyleProjection()
    {
        var d3d = Matrix4x4.CreatePerspectiveFieldOfView(Fov, 1.5f, 0.5f, 100f);

        // The System.Numerics version maps near to 0, which is why the GL helper exists.
        Assert.AreEqual(0f, NdcDepth(new Vector3(0, 0, -0.5f), d3d), 1e-5f);
    }

    [TestMethod]
    public void Perspective_HonorsAspectRatio()
    {
        const float Aspect = 16f / 9f;
        var projection = GlProjection.PerspectiveFieldOfView(Fov, Aspect, 0.1f, 50f);
        var distance = 10f;
        var halfHeight = distance * MathF.Tan(Fov / 2);

        var topEdge = Ndc(new Vector3(0, halfHeight, -distance), projection);
        var rightEdge = Ndc(new Vector3(halfHeight * Aspect, 0, -distance), projection);

        Assert.AreEqual(1f, topEdge.Y, 1e-5f);
        Assert.AreEqual(1f, rightEdge.X, 1e-5f);
    }

    [TestMethod]
    public void Perspective_IsRightHandedLookingDownNegativeZ()
    {
        var projection = GlProjection.PerspectiveFieldOfView(Fov, 1f, 0.1f, 50f);

        var inFront = Vector4.Transform(new Vector4(0, 0, -5, 1), projection);
        var behind = Vector4.Transform(new Vector4(0, 0, 5, 1), projection);

        Assert.IsGreaterThan(0f, inFront.W);
        Assert.IsLessThan(0f, behind.W);
    }

    [TestMethod]
    [DataRow(0f, 1f, 0.1f, 10f)]
    [DataRow(MathF.PI, 1f, 0.1f, 10f)]
    [DataRow(float.NaN, 1f, 0.1f, 10f)]
    [DataRow(Fov, 0f, 0.1f, 10f)]
    [DataRow(Fov, float.PositiveInfinity, 0.1f, 10f)]
    [DataRow(Fov, 1f, 0f, 10f)]
    [DataRow(Fov, 1f, float.PositiveInfinity, 10f)]
    [DataRow(Fov, 1f, 10f, 10f)]
    [DataRow(Fov, 1f, 0.1f, float.PositiveInfinity)]
    public void Perspective_RejectsInvalidArguments(float fov, float aspect, float near, float far)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GlProjection.PerspectiveFieldOfView(fov, aspect, near, far));
    }

    [TestMethod]
    public void Camera_ViewMatrixPutsTargetStraightAheadOnNegativeZ()
    {
        var camera = new Camera(new Vector3(4, 3.5f, 6), new Vector3(0, 0.5f, 0), Fov, 0.1f, 100f);
        var distance = Vector3.Distance(camera.Position, camera.Target);

        var target = Vector3.Transform(camera.Target, camera.ViewMatrix);
        var eye = Vector3.Transform(camera.Position, camera.ViewMatrix);

        Assert.AreEqual(0f, target.X, 1e-5f);
        Assert.AreEqual(0f, target.Y, 1e-5f);
        Assert.AreEqual(-distance, target.Z, 1e-5f);
        Assert.AreEqual(0f, eye.Length(), 1e-5f);
    }

    [TestMethod]
    public void Camera_ViewMatrixKeepsWorldUpPointingUp()
    {
        var camera = new Camera(new Vector3(4, 3.5f, 6), Vector3.Zero, Fov, 0.1f, 100f);

        var up = Vector3.TransformNormal(Vector3.UnitY, camera.ViewMatrix);

        Assert.IsGreaterThan(0f, up.Y);
        Assert.AreEqual(0f, up.X, 1e-5f);
    }

    [TestMethod]
    public void Camera_ProjectionUsesGlDepthAndGivenAspect()
    {
        var camera = new Camera(Vector3.UnitZ * 5, Vector3.Zero, Fov, 0.5f, 80f);

        var projection = camera.GetProjectionMatrix(2f);

        Assert.AreEqual(GlProjection.PerspectiveFieldOfView(Fov, 2f, 0.5f, 80f), projection);
    }

    [TestMethod]
    [DataRow(1280, 720, 1280f / 720f)]
    [DataRow(640, 480, 640f / 480f)]
    [DataRow(0, 480, 1f)]
    [DataRow(640, 0, 1f)]
    public void Camera_AspectRatioIsWidthOverHeight(int width, int height, float expected)
    {
        Assert.AreEqual(expected, Camera.AspectRatio(width, height), 1e-6f);
    }

    [TestMethod]
    public void Camera_UpCanBeOverridden()
    {
        var camera = new Camera(Vector3.UnitY * 5, Vector3.Zero, Fov, 0.1f, 10f) { Up = -Vector3.UnitZ };

        var target = Vector3.Transform(camera.Target, camera.ViewMatrix);

        Assert.AreEqual(-5f, target.Z, 1e-5f);
        Assert.AreEqual(-Vector3.UnitZ, camera.Up);
    }

    private static Vector3 Ndc(Vector3 viewPosition, Matrix4x4 projection)
    {
        var clip = Vector4.Transform(new Vector4(viewPosition, 1), projection);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    private static float NdcDepth(Vector3 viewPosition, Matrix4x4 projection) => Ndc(viewPosition, projection).Z;
}
