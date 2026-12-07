using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameSceneTests
{
    private const int ExcavatorInstances = 5 + 1 + 8;

    [TestMethod]
    public void NewScene_SpawnsTrackedWithBucketAtTheSpawnPoint()
    {
        var scene = new GameScene();

        Assert.AreEqual(new ExcavatorSelection("tracked", "bucket"), scene.Selection);
        Assert.AreEqual(GameScene.SpawnPose, scene.Excavator.Pose);
        Assert.AreEqual(new VehiclePose(Vector3.Zero, 0), GameScene.SpawnPose);
        Assert.AreEqual(scene.Excavator.Definition.DefaultJointAngles, scene.Excavator.Joints);
        Assert.AreEqual(1, scene.SpawnCount);
        Assert.AreSame(PartsCatalog.Default, scene.Catalog);
    }

    [TestMethod]
    public void TryRespawn_ReplacesTheExcavatorAtTheSpawnPointWithDefaultJoints()
    {
        var scene = new GameScene();
        var old = scene.Excavator;
        old.Pose = new VehiclePose(new Vector3(5, 0, 5), 1);
        old.SetJoint(JointKind.Boom, 0.9f);

        var respawned = scene.TryRespawn(new ExcavatorSelection("wheeled", "ditch-bucket"), out var errors);

        Assert.IsTrue(respawned);
        Assert.IsEmpty(errors);
        Assert.AreNotSame(old, scene.Excavator);
        Assert.AreSame(BuiltInParts.Wheeled, scene.Excavator.Definition.Undercarriage);
        Assert.AreSame(BuiltInParts.DitchBucket, scene.Excavator.Definition.Tool);
        Assert.AreEqual(GameScene.SpawnPose, scene.Excavator.Pose);
        Assert.AreEqual(scene.Excavator.Definition.DefaultJointAngles, scene.Excavator.Joints);
        Assert.AreEqual(2, scene.SpawnCount);
        Assert.AreEqual(new ExcavatorSelection("wheeled", "ditch-bucket"), scene.Selection);
    }

    [TestMethod]
    public void TryRespawn_InvalidSelection_KeepsTheCurrentExcavator()
    {
        var scene = new GameScene(PartsCatalogTests.CatalogWithMiniBucket());
        var current = scene.Excavator;

        var respawned = scene.TryRespawn(new ExcavatorSelection("wheeled", "mini-bucket"), out var errors);

        Assert.IsFalse(respawned);
        Assert.AreEqual(DefinitionProblem.CouplerMismatch, errors.Single().Problem);
        Assert.AreSame(current, scene.Excavator);
        Assert.AreEqual(1, scene.SpawnCount);
    }

    [TestMethod]
    public void Snapshot_ReportsConfigurationPoseJointsAndToolTip()
    {
        var scene = new GameScene();
        scene.TryRespawn(new ExcavatorSelection("wheeled", "bucket"), out _);

        var snapshot = scene.Snapshot();

        Assert.AreEqual("wheeled", snapshot.Undercarriage);
        Assert.AreEqual("bucket", snapshot.Tool);
        Assert.AreEqual(new Diagnostics.Point3(0, 0, 0), snapshot.Position);
        Assert.AreEqual(0f, snapshot.Heading);
        Assert.AreEqual(scene.Excavator.Joints, snapshot.Joints);
        Assert.AreEqual(Diagnostics.Point3.From(scene.Excavator.ToolTip), snapshot.ToolTip);
        Assert.AreEqual(2, snapshot.SpawnCount);
    }

    [TestMethod]
    public void Render_ClearsThenBeginsFrameThenDrawsOnce()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        CollectionAssert.AreEqual(new[] { "Clear", "BeginFrame", "DrawInstances" }, graphics.Calls.Where(call => call != "CreateMesh").ToArray());
        Assert.AreEqual(GameScene.SkyColor, graphics.Clears.Single());
    }

    [TestMethod]
    public void Render_DrawsGroundAndExcavatorInOneSortedBatch()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        var (meshes, models) = graphics.Draws.Single();
        Assert.HasCount(1 + ExcavatorInstances, meshes);
        CollectionAssert.AreEqual(meshes.Order().ToArray(), meshes, "Sorted by mesh.");
        Assert.AreEqual(64 * 64 * 2, graphics.Meshes[meshes[0]].TriangleCount, "The ground is created first.");
        Assert.AreEqual(Matrix4x4.Identity, models[0]);
        Assert.AreEqual(1 + ExcavatorInstances, graphics.LastFrameStats.DrawCalls);
    }

    [TestMethod]
    public void Render_CreatesMeshesOnlyOncePerDevice()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);
        var created = graphics.Meshes.Count;
        scene.Render(graphics, alpha: 0.5);

        Assert.AreEqual(created, graphics.Meshes.Count);
        Assert.HasCount(2, graphics.Draws);
        CollectionAssert.AreEqual(graphics.Draws[0].Meshes, graphics.Draws[1].Meshes);
    }

    [TestMethod]
    public void Render_AfterRespawn_DrawsTheNewConfiguration()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);
        var before = graphics.Meshes.Count;

        scene.TryRespawn(new ExcavatorSelection("wheeled", "ditch-bucket"), out _);
        scene.Render(graphics, alpha: 0);

        Assert.AreEqual(before + 2, graphics.Meshes.Count, "Only the wheeled undercarriage and the ditch bucket are new.");
        CollectionAssert.AreNotEqual(graphics.Draws[0].Meshes, graphics.Draws[1].Meshes);
    }

    [TestMethod]
    public void Render_RecreatesMeshesOnANewDevice()
    {
        var scene = new GameScene();
        scene.Render(new FakeGraphicsDevice(), alpha: 0);
        var other = new FakeGraphicsDevice();

        scene.Render(other, alpha: 0);

        Assert.AreEqual(1 + 12, other.Meshes.Count);
        Assert.AreEqual(1 + ExcavatorInstances, other.LastFrameStats.DrawCalls);
    }

    [TestMethod]
    public void Render_UsesCameraAndDrawingBufferAspectEveryFrame()
    {
        var graphics = new FakeGraphicsDevice(1280, 720);
        var scene = new GameScene();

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
    public void Camera_FramesTheExcavatorFromTheElevatedFrontLeft()
    {
        var scene = new GameScene();
        var camera = scene.Camera;
        var viewProjection = camera.ViewMatrix * camera.GetProjectionMatrix(16f / 9f);

        // The house, the cab and the tool tip are all on screen.
        foreach (var point in new[] { Vector3.Zero, new Vector3(-2.75f, 1f, 0), new Vector3(1f, 2.9f, -1f), scene.Excavator.ToolTip })
        {
            var clip = Vector4.Transform(new Vector4(point, 1), viewProjection);
            var ndc = new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
            Assert.IsTrue(MathF.Abs(ndc.X) < 0.9f && MathF.Abs(ndc.Y) < 0.9f, $"{point} is off screen: {ndc}.");
        }

        Assert.IsGreaterThan(0f, camera.Position.X, "Camera in front of the machine.");
        Assert.IsLessThan(0f, camera.Position.Z, "Camera on the cab's (left) side.");
        Assert.IsGreaterThan(camera.Target.Y, camera.Position.Y, "Camera looks down.");
    }

    [TestMethod]
    public void GroundMesh_Is64MetersSquareAtYZeroFacingUp()
    {
        var ground = GameScene.CreateGroundMesh();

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
        var ground = GameScene.CreateGroundMesh();

        // Quads are emitted x-major, z-minor; 4 vertices per 1 m cell.
        Assert.AreEqual(GameScene.GroundColorA, ground.GetColor(0));
        Assert.AreEqual(GameScene.GroundColorB, ground.GetColor(4));
        Assert.AreEqual(GameScene.GroundColorB, ground.GetColor(64 * 4));
        Assert.AreEqual(GameScene.GroundColorA, ground.GetColor((64 * 4) + 4));
        Assert.AreEqual(1f, ground.GetPosition(4).Z - ground.GetPosition(0).Z, 1e-6f);
    }

    [TestMethod]
    public void Excavator_StandsOnTheGround()
    {
        foreach (var undercarriage in PartsCatalog.Default.Undercarriages)
        {
            var scene = new GameScene();
            scene.TryRespawn(new ExcavatorSelection(undercarriage.Id, "bucket"), out _);
            var mesh = ExcavatorMeshes.Build(undercarriage);
            var world = scene.Excavator.Transforms[ComponentKind.Undercarriage];

            var lowest = Enumerable.Range(0, mesh.VertexCount).Min(i => Vector3.Transform(mesh.GetPosition(i), world).Y);

            Assert.AreEqual(0f, lowest, 1e-4f, undercarriage.Id);
            Assert.IsGreaterThan(0f, scene.Excavator.ToolTip.Y, $"{undercarriage.Id}: the tool starts above the ground.");
        }
    }

    [TestMethod]
    public void Update_DoesNothing()
    {
        var scene = new GameScene();
        var before = scene.Snapshot();

        scene.Update(new GameTime(0, 1.0 / 60), InputState.None);

        Assert.AreEqual(before, scene.Snapshot());
    }

    [TestMethod]
    public void Render_RejectsNullGraphics()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new GameScene().Render(null!, 0));
    }
}
