using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ReferenceSceneTests
{
    [TestMethod]
    public void Render_ClearsThenBeginsFrameThenDrawsOnce()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new ReferenceScene();

        scene.Render(graphics, alpha: 0);

        CollectionAssert.AreEqual(
            new[] { "CreateMesh", "CreateMesh", "Clear", "BeginFrame", "DrawInstances" },
            graphics.Calls);
        Assert.AreEqual(ReferenceScene.SkyColor, graphics.Clears.Single());
    }

    [TestMethod]
    public void Render_DrawsGroundAndCubeInOneBatch()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new ReferenceScene();

        scene.Render(graphics, alpha: 0);

        var (meshes, models) = graphics.Draws.Single();
        Assert.HasCount(2, meshes);
        var ground = graphics.Meshes[meshes[0]];
        var cube = graphics.Meshes[meshes[1]];
        Assert.AreEqual(64 * 64 * 2, ground.TriangleCount);
        Assert.AreEqual(12, cube.TriangleCount);
        Assert.AreEqual(Matrix4x4.Identity, models[0]);
        Assert.AreEqual(Matrix4x4.CreateTranslation(0, 0.5f, 0), models[1]);
        Assert.AreEqual(new RenderStats(2, (64 * 64 * 2) + 12), graphics.LastFrameStats);
    }

    [TestMethod]
    public void Render_CreatesMeshesOnlyOncePerDevice()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new ReferenceScene();

        scene.Render(graphics, alpha: 0);
        scene.Render(graphics, alpha: 0.5);

        Assert.HasCount(2, graphics.Meshes);
        Assert.HasCount(2, graphics.Draws);
        CollectionAssert.AreEqual(graphics.Draws[0].Meshes, graphics.Draws[1].Meshes);
    }

    [TestMethod]
    public void Render_RecreatesMeshesOnANewDevice()
    {
        var scene = new ReferenceScene();
        scene.Render(new FakeGraphicsDevice(), alpha: 0);
        var other = new FakeGraphicsDevice();

        scene.Render(other, alpha: 0);

        Assert.HasCount(2, other.Meshes);
        Assert.AreEqual(2, other.LastFrameStats.DrawCalls);
    }

    [TestMethod]
    public void Render_UsesCameraAndDrawingBufferAspectEveryFrame()
    {
        var graphics = new FakeGraphicsDevice(1280, 720);
        var scene = new ReferenceScene();

        scene.Render(graphics, alpha: 0);
        graphics.Width = 600;
        graphics.Height = 600;
        scene.Render(graphics, alpha: 0);

        Assert.AreEqual(scene.Camera.ViewMatrix, graphics.Frames[0].View);
        Assert.AreEqual(scene.Camera.GetProjectionMatrix(1280f / 720f), graphics.Frames[0].Projection);
        Assert.AreEqual(scene.Camera.GetProjectionMatrix(1f), graphics.Frames[1].Projection);
        Assert.AreEqual(scene.Lighting, graphics.Frames[1].Lighting);
    }

    [TestMethod]
    public void Camera_LooksAtCubeFromElevatedObliqueAngle()
    {
        var camera = new ReferenceScene().Camera;

        var direction = Vector3.Normalize(camera.Target - camera.Position);

        Assert.AreEqual(new Vector3(0, ReferenceScene.CubeSize / 2, 0), camera.Target);
        Assert.IsLessThan(-0.2f, direction.Y, "Camera should look down.");
        Assert.IsGreaterThan(0.2f, MathF.Abs(direction.X), "Camera should be off the Z axis.");
        Assert.IsGreaterThan(0.2f, MathF.Abs(direction.Z), "Camera should be off the X axis.");
    }

    [TestMethod]
    public void CubeMesh_RestsOnTheGround()
    {
        var graphics = new FakeGraphicsDevice();
        new ReferenceScene().Render(graphics, alpha: 0);
        var cube = graphics.Meshes[graphics.Draws[0].Meshes[1]];

        var ys = Enumerable.Range(0, cube.VertexCount).Select(i => Vector3.Transform(cube.GetPosition(i), ReferenceScene.CubeTransform).Y).ToArray();

        Assert.AreEqual(0f, ys.Min(), 1e-6f);
        Assert.AreEqual(1f, ys.Max(), 1e-6f);
        Assert.AreEqual(ReferenceScene.CubeColor, cube.GetColor(0));
    }

    [TestMethod]
    public void GroundMesh_Is64MetersSquareAtYZeroFacingUp()
    {
        var ground = ReferenceScene.CreateGroundMesh();

        Assert.AreEqual(64 * 64 * 4, ground.VertexCount);
        for (var i = 0; i < ground.VertexCount; i++)
        {
            var p = ground.GetPosition(i);
            Assert.AreEqual(0f, p.Y);
            Assert.IsTrue(p.X is >= -32 and <= 32 && p.Z is >= -32 and <= 32, $"Vertex {i} outside the plane: {p}");
            Assert.AreEqual(Vector3.UnitY, ground.GetNormal(i));
        }
    }

    [TestMethod]
    public void GroundMesh_AlternatesColorsPerMeter()
    {
        var ground = ReferenceScene.CreateGroundMesh();

        // Quads are emitted x-major, z-minor; 4 vertices per 1 m cell.
        Assert.AreEqual(ReferenceScene.GroundColorA, ground.GetColor(0));
        Assert.AreEqual(ReferenceScene.GroundColorB, ground.GetColor(4));
        Assert.AreEqual(ReferenceScene.GroundColorB, ground.GetColor(64 * 4));
        Assert.AreEqual(ReferenceScene.GroundColorA, ground.GetColor((64 * 4) + 4));
        Assert.AreEqual(1f, ground.GetPosition(4).Z - ground.GetPosition(0).Z, 1e-6f);
    }

    [TestMethod]
    public void Update_DoesNothing()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new ReferenceScene();

        scene.Update(new GameTime(0, 1.0 / 60), InputState.None);

        Assert.IsEmpty(graphics.Calls);
    }

    [TestMethod]
    public void Render_RejectsNullGraphics()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new ReferenceScene().Render(null!, 0));
    }
}
