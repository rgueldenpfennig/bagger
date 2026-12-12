using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Soil;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameSceneTests
{
    // Parts, coupler, barrel + rod per cylinder (#26: plus the hose pieces).
    private const int ExcavatorInstances = 5 + 1 + 8 + HosePieces;

    // Two hoses per cylinder, each a chain of straight pieces (one instance each).
    private const int HosePieces = 4 * 2 * HoseRouting.Pieces;

    // Meshes the excavator uploads: 5 parts, the coupler, a barrel and a rod per cylinder size and the hose piece.
    private const int ExcavatorMeshCount = 5 + 1 + (3 * 2) + 1;

    // Triangles of the shape detail (#26), the same for both undercarriages:
    // house: 8 boxes chamfered (+32 each) = 256, 2 counterweight bolts (6-sided cylinders, 20) = 40;
    // boom: 4 pin bolts (hexagonal prisms, 20) = 80, 2 pipes and 4 fittings (capped 8-sided tubes, 16 + 12) = 168;
    // stick: the chamfered valve block 44 and 2 fittings 56; barrels: 2 fittings each × 4 drawn = 224;
    // hoses: 24 pieces × 16 (open 8-sided tubes) = 384.
    private const int ShapeDetailTriangles = 256 + 40 + 80 + 168 + 44 + 56 + 224 + 384;
    private const int SoilChunks = 8 * 8;
    private const int SoilTriangles = SoilChunks * 32 * 32 * 2;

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
    public void Render_ClearsBeginsFrameDrawsTheShadowCastersThenDrawsOnce()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        CollectionAssert.AreEqual(new[] { "Clear", "BeginFrame", "DrawShadowCasters", "DrawInstances" }, graphics.Calls.Where(call => call != "CreateMesh").ToArray());
        Assert.AreEqual(GameScene.ClearColor, graphics.Clears.Single());
    }

    [TestMethod]
    public void Render_DrawsSoilChunksAndExcavatorInOneSortedBatch()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        var (meshes, models) = graphics.Draws.Single();
        Assert.HasCount(SoilChunks + ExcavatorInstances, meshes);
        CollectionAssert.AreEqual(meshes.Order().ToArray(), meshes, "Sorted by mesh.");
        for (var i = 0; i < SoilChunks; i++)
        {
            Assert.AreEqual(32 * 32 * 2, graphics.Meshes[meshes[i]].TriangleCount, "The soil chunks are created first.");
            Assert.AreEqual(Matrix4x4.Identity, models[i]);
        }

        Assert.AreEqual(SoilChunks + (2 * ExcavatorInstances), graphics.LastFrameStats.DrawCalls, "The excavator is drawn again into the shadow map.");
        Assert.AreEqual(SoilChunks, scene.ChunksRebuiltLastFrame);
    }

    [TestMethod]
    [DataRow("tracked", 1540, 1232)]
    [DataRow("wheeled", 1396, 976)]
    public void Render_RoundPartsAddABoundedNumberOfTrianglesAndNoDrawCalls(string undercarriage, int facetedTriangles, int added)
    {
        // Round parts went from 12 to 24 segments (wheels and the slewing ring from 16), cylinders and the exhaust
        // from 8 to 16. A prism of n segments has 4n − 4 triangles, so each part grows by 4 × the added segments:
        // common:  boom 3 + stick 3 + coupler 1 rounds × 48, exhaust 32, 4 cylinders × (barrel + rod) × 32 = 624;
        // tracked: 12 sprockets, idlers and rollers × 48 + slewing ring 32 = 608;
        // wheeled: 4 tires × 32 + 4 hubs × 48 + slewing ring 32 = 352.
        // Smooth side walls share vertices but keep the triangles, and every part is still one mesh (one draw call).
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene { Shadows = default }; // Only the main pass: the shadow pass is pinned in ShadowSceneTests.
        Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection(undercarriage, "bucket"), out _));

        scene.Render(graphics, alpha: 0);

        Assert.AreEqual(SoilChunks + ExcavatorInstances, graphics.LastFrameStats.DrawCalls, "Round parts add no draw calls.");
        Assert.AreEqual(SoilTriangles + facetedTriangles + added + ShapeDetailTriangles, graphics.LastFrameStats.Triangles);
        Assert.IsLessThan(0.01, (double)added / SoilTriangles, "The frame grows by less than 1 %.");
    }

    [TestMethod]
    public void ClearColor_IsTheSkyThroughTheDisplayPipeline()
    {
        var sky = ColorPipeline.ToDisplay(GameScene.SkyColor.Linear);

        Assert.AreEqual(new Vector4(sky, 1f), GameScene.ClearColor);
        Assert.IsLessThan(1e-5f, Vector3.Distance(GameScene.SkyColor.Srgb, sky), "The sky is below the tone map's shoulder, so it shows as written.");
    }

    [TestMethod]
    [DataRow("tracked")]
    [DataRow("wheeled")]
    public void Render_ShapeDetailAddsOnlyTheHosePiecesAsDrawCalls(string undercarriage)
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene { Shadows = default };
        Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection(undercarriage, "bucket"), out _));

        scene.Render(graphics, alpha: 0);

        // Chamfers, bolts, pipes and fittings are part of the existing meshes; each hose piece is one instance.
        Assert.AreEqual(SoilChunks + 14 + HosePieces, graphics.LastFrameStats.DrawCalls);
        Assert.IsLessThanOrEqualTo(24, HosePieces, "The documented bound on the extra draw calls (src/Bagger.Core/Graphics/README.md).");
        Assert.IsLessThan(0.01, (double)ShapeDetailTriangles / graphics.LastFrameStats.Triangles, "The detail adds less than 1 % of the frame's triangles.");
    }

    [TestMethod]
    public void Lighting_HasASkyAboveADarkerGroundBounce()
    {
        var lighting = new GameScene().Lighting;

        Assert.IsTrue(Vector3.Max(lighting.SkyColor, lighting.GroundColor) == lighting.SkyColor && lighting.SkyColor != lighting.GroundColor, "The ground bounce is darker than the sky in every channel.");
        Assert.IsGreaterThan(lighting.SkyColor.X, lighting.SkyColor.Z, "The sky is slightly blue.");
        Assert.IsGreaterThan(lighting.Ambient(-Vector3.UnitY).Y, lighting.Ambient(Vector3.UnitX).Y, "Sides get more ambient than undersides.");
        Assert.IsGreaterThan(lighting.Ambient(Vector3.UnitX).Y, lighting.Ambient(Vector3.UnitY).Y, "Sides get less ambient than tops.");
    }

    [TestMethod]
    public void Render_RebuildsNoChunkWhileTheSoilIsUnchanged()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);

        scene.Render(graphics, alpha: 0);

        Assert.AreEqual(0, scene.ChunksRebuiltLastFrame);
        Assert.IsEmpty(graphics.UpdatedMeshes);
    }

    [TestMethod]
    public void Render_ReuploadsTheChunksAnEditChanged()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);
        var chunkMeshes = graphics.Draws[0].Meshes[..SoilChunks];

        scene.Soil.Deposit(new Vector3(4, 0, 4), 0.5);
        scene.Render(graphics, alpha: 0);

        Assert.AreEqual(1, scene.ChunksRebuiltLastFrame, "(4, 4) lies inside chunk (4, 4) of 8 × 8.");
        Assert.AreEqual(chunkMeshes[(4 * 8) + 4], graphics.UpdatedMeshes.Single());
        CollectionAssert.AreEqual(graphics.Draws[0].Meshes, graphics.Draws[1].Meshes, "Handles stay the same.");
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

        Assert.AreEqual(SoilChunks + ExcavatorMeshCount, other.Meshes.Count);
        Assert.AreEqual(SoilChunks + (2 * ExcavatorInstances), other.LastFrameStats.DrawCalls);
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
    public void Soil_IsAFlat64MeterSquareOverTheFloorByDefault()
    {
        var scene = new GameScene();

        Assert.IsInstanceOfType<HeightfieldSoil>(scene.Soil);
        Assert.AreEqual(new BoundingBox(new Vector3(-32, -4, -32), new Vector3(32, 0, 32)), scene.Soil.Bounds);
        Assert.AreEqual(64.0 * 64 * 4, scene.Soil.TotalVolume, 1e-6);
        Assert.AreEqual(GameScene.GroundSize, scene.Soil.Bounds.Size.X);
    }

    [TestMethod]
    public void NewScene_WithASoilOtherThanAHeightfield_NeedsAMesher()
    {
        var soil = new FlatSoil();

        Assert.ThrowsExactly<ArgumentException>(() => new GameScene(soil: soil));
        Assert.AreSame(soil, new GameScene(soil: soil, mesher: new HeightfieldMesher(new HeightfieldSoil())).Soil);
    }

    [TestMethod]
    public void NewScene_OnTheSlopeTerrain_SpawnsOnTheGroundAndFlat()
    {
        var scene = new GameScene(soil: TestTerrains.Create(TestTerrain.TestSlope));

        Assert.AreEqual(GameScene.SpawnPose, scene.Excavator.Pose, "The spawn point is flat, before the ramp.");
    }

    [TestMethod]
    public void NewScene_LoadsTheFlatLevelUnlessGivenItsOwnSoil()
    {
        Assert.AreEqual(TestTerrain.Flat, new GameScene().Level);
        Assert.IsNull(new GameScene(soil: new HeightfieldSoil()).Level);
    }

    [TestMethod]
    public void LoadLevel_ReplacesTheSoilAndRespawnsTheSameConfigurationAtTheSpawnPoint()
    {
        var scene = new GameScene();
        scene.TryRespawn(new ExcavatorSelection("wheeled", "ditch-bucket"), out _);
        scene.Excavator.Pose = new VehiclePose(new Vector3(5, 0, 5), 1);
        var oldSoil = scene.Soil;
        var oldId = scene.MachineId;

        scene.LoadLevel(TestTerrain.TestPit);

        Assert.AreEqual(TestTerrain.TestPit, scene.Level);
        Assert.AreNotSame(oldSoil, scene.Soil);
        Assert.AreEqual(-TestTerrains.PitDepth, scene.Soil.SurfaceHeight(TestTerrains.PitCenter.X, TestTerrains.PitCenter.Y));
        Assert.AreEqual(new ExcavatorSelection("wheeled", "ditch-bucket"), scene.Selection);
        Assert.AreEqual(GameScene.SpawnPose, scene.Excavator.Pose);
        Assert.AreEqual(3, scene.SpawnCount);
        Assert.IsFalse(scene.World.Contains(oldId));
        Assert.AreEqual(new ExcavatorCamera(scene.Excavator).Camera, scene.Camera);
    }

    [TestMethod]
    public void LoadLevel_DeletesTheOldChunkMeshesAndDrawsTheNewSoil()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);
        var oldChunks = graphics.Draws[0].Meshes[..SoilChunks];

        scene.LoadLevel(TestTerrain.TestSlope);
        scene.Render(graphics, alpha: 0);

        CollectionAssert.AreEquivalent(oldChunks, graphics.DeletedMeshes);
        Assert.AreEqual(SoilChunks, scene.ChunksRebuiltLastFrame);
        Assert.AreEqual(SoilChunks + ExcavatorMeshCount, graphics.Meshes.Count, "New chunks; the excavator meshes are reused.");
        Assert.HasCount(SoilChunks + ExcavatorInstances, graphics.Draws[1].Meshes);
    }

    [TestMethod]
    public void NewScene_OnRaisedGround_SpawnsOnTheSurface()
    {
        var scene = new GameScene(soil: new HeightfieldSoil(surface: static (_, _) => 1.5f));

        Assert.AreEqual(1.5f, scene.Excavator.Pose.Position.Y, 1e-5f);
        Assert.AreEqual(1.5f, scene.Snapshot().Position.Y, 1e-5f);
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
