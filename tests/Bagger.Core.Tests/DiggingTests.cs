using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Soil;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class DiggingTests
{
    private const float Dt = 1f / 60;
    private const float Degrees = MathF.PI / 180;
    private static readonly PlayArea Area = new(64);

    // The boom 20° down, the stick at −115° and the bucket straight along it: the bucket is about 2 m underground.
    private static readonly JointAngles Buried = new(0, -20 * Degrees, -115 * Degrees, 0);

    private static readonly ControlInput Lower = new(0, 0, 0, Boom: -1, 0, 0);
    private static readonly ControlInput Curl = new(0, 0, 0, 0, 0, Tool: -1);
    private static readonly ControlInput Raise = new(0, 0, 0, Boom: 1, 0, 0);
    private static readonly ControlInput SwingLeft = new(0, 0, Swing: 1, 0, 0, 0);
    private static readonly ControlInput Dump = new(0, 0, 0, 0, 0, Tool: 1);

    [TestMethod]
    public void DigCarryDumpCycle_FillsAndEmptiesTheBucketAndConservesTheVolume()
    {
        var scene = new GameScene();
        var start = scene.Soil.TotalVolume;
        var tick = 0L;
        void Run(ControlInput controls, int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                scene.Update(new GameTime(tick++, Dt), controls);
                Assert.AreEqual(start, scene.Soil.TotalVolume + scene.Excavator.FillVolume, 1e-6, $"Tick {tick}: soil + tool volume.");
            }
        }

        Run(Lower, 60);
        Assert.AreEqual(0.0, scene.Excavator.FillVolume, "Lowering the bucket's back into the soil takes nothing up.");
        Run(Curl, 90);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, scene.Excavator.FillVolume, 1e-6, "Curling scoops a full bucket.");
        Assert.IsLessThan(start, scene.Soil.TotalVolume);
        var hole = scene.Excavator.ToolTip;
        Run(Raise, 60);
        Run(SwingLeft, 120);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, scene.Excavator.FillVolume, 1e-6, "A curled bucket holds its soil while carried.");
        Run(Dump, 180);
        Assert.AreEqual(0.0, scene.Excavator.FillVolume, "Dumping empties it.");
        Assert.AreEqual(start, scene.Soil.TotalVolume, 1e-6);
        var pile = scene.Excavator.ToolTip;
        Assert.IsGreaterThan(0.05f, scene.Soil.SurfaceHeight(pile.X, pile.Z), "The soil forms a pile below the bucket.");
        Assert.IsLessThan(-0.05f, scene.Soil.SurfaceHeight(hole.X, hole.Z), "A hole where it dug.");

        Run(ControlInput.None, 600);
        Assert.IsTrue(scene.Soil.IsSettled, "The pile and the hole settle within ten seconds.");
        Assert.AreEqual(start, scene.Soil.TotalVolume, 1e-6);
    }

    [TestMethod]
    public void Cutting_SlowsBoomStickAndToolAndStopsTheDrive_ButNotTheSwing()
    {
        // A bucket too large to fill keeps cutting while it curls through the soil.
        var definition = ExcavatorDefinitionTests.Default(tool: BuiltInParts.Bucket with { Id = "huge", Capacity = 1000 });
        var cutting = Curling(definition, new HeightfieldSoil(), out var cutTicks);
        var free = Curling(definition, new HeightfieldSoil(surface: static (_, _) => -3.9f), out var freeTicks);

        Assert.AreEqual(60, cutTicks, "Every tick moved the bucket into the soil.");
        Assert.AreEqual(0, freeTicks);
        var tool = definition.GetJoint(JointKind.Tool).Motion.MaxSpeed;
        Assert.AreEqual(-tool * DigTuning.Resistance, cutting.JointSpeeds.Tool, 1e-5f);
        Assert.AreEqual(-tool, free.JointSpeeds.Tool, 1e-5f);
        Assert.AreEqual(0f, cutting.Drive.Speed, "The machine cannot drive while it cuts.");
        Assert.AreEqual(0f, cutting.Drive.YawRate);
        Assert.IsGreaterThan(0f, free.Drive.Speed);
        Assert.AreEqual(free.JointSpeeds.Swing, cutting.JointSpeeds.Swing, "The swing is not slowed.");
    }

    [TestMethod]
    public void Dig_AfterTheExcavatorWasPlaced_CountsTheToolAsStandingStill()
    {
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = Buried };
        excavator.Dig(soil, Dt);
        var opening = Vector3.TransformNormal(BuiltInParts.Bucket.Digging.OpeningNormal, excavator.Transforms[ComponentKind.Tool]);

        excavator.Pose = excavator.Pose with { Position = opening * 0.5f };
        excavator.Dig(soil, Dt);
        excavator.SetJoint(JointKind.Tool, -10 * Degrees);
        excavator.Dig(soil, Dt);

        Assert.IsFalse(excavator.IsCutting, "Placing the excavator is not a movement of its tool.");
        Assert.AreEqual(0.0, excavator.FillVolume);
        Assert.ThrowsExactly<ArgumentNullException>(() => excavator.Dig(null!, Dt));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => excavator.Dig(soil, 0));
    }

    [TestMethod]
    public void ToolChange_IsBlockedWhileTheToolHoldsSoil()
    {
        var scene = new GameScene();
        Fill(scene);
        Assert.IsTrue(scene.Excavator.IsHoldingSoil);

        Assert.IsFalse(scene.TryCycleTool());
        scene.Update(new GameTime(0, Dt), new ControlInput(0, 0, 0, 0, 0, 0, ChangeTool: true));

        Assert.AreEqual(BuiltInParts.Bucket.Id, scene.Excavator.Definition.Tool.Id);
        Assert.ThrowsExactly<InvalidOperationException>(() => scene.Excavator.ChangeTool(BuiltInParts.DitchBucket));
        Assert.IsFalse(scene.World.Events.GetRecent().Any(record => record.Type == "ToolChanged"));
    }

    [TestMethod]
    public void ToolChange_WorksAgainOnceTheToolIsEmpty()
    {
        var scene = new GameScene();
        Fill(scene);
        for (var i = 0; i < 240; i++)
        {
            scene.Update(new GameTime(i, Dt), Dump);
        }

        for (var i = 0; i < 60; i++)
        {
            scene.Update(new GameTime(i, Dt), ControlInput.None);
        }

        Assert.IsFalse(scene.Excavator.IsHoldingSoil);
        Assert.IsTrue(scene.TryCycleTool());
        Assert.AreEqual(BuiltInParts.DitchBucket.Id, scene.Excavator.Definition.Tool.Id);
    }

    [TestMethod]
    public void Snapshot_ShowsTheToolFillCapacityAndCutting()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(Dt, maxFrameSeconds: 1), scene: scene);
        var empty = shell.Snapshot();
        Fill(scene, curlTicks: 0);
        for (var i = 0; i < 60 && !scene.Excavator.IsCutting; i++)
        {
            scene.Update(new GameTime(i, Dt), Curl);
        }

        var cutting = shell.Snapshot();

        Assert.AreEqual(0.0, empty.ToolFill);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, empty.ToolCapacity!.Value, 1e-6);
        Assert.IsFalse(empty.IsCutting);
        Assert.IsGreaterThan(0.0, cutting.ToolFill!.Value);
        Assert.IsTrue(cutting.IsCutting);
    }

    /// <summary>An excavator whose bucket curled a few ticks through flat soil: partly filled, not full.</summary>
    internal static Excavator PartlyFilled()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = new(0, 20 * Degrees, -115 * Degrees, -30 * Degrees) };
        var soil = new HeightfieldSoil();
        excavator.Dig(soil, Dt);
        for (var i = 0; i < 6; i++)
        {
            excavator.Update(Curl, Dt, Area);
            excavator.Dig(soil, Dt);
        }

        Assert.IsTrue(excavator.IsHoldingSoil);
        Assert.IsLessThan(BuiltInParts.Bucket.Capacity, excavator.FillVolume);
        return excavator;
    }

    // Lowers the boom and curls the bucket into the flat soil of `scene` (a full bucket after 90 ticks of curling).
    private static void Fill(GameScene scene, int curlTicks = 90)
    {
        for (var i = 0; i < 60; i++)
        {
            scene.Update(new GameTime(i, Dt), Lower);
        }

        for (var i = 0; i < curlTicks; i++)
        {
            scene.Update(new GameTime(i, Dt), Curl);
        }
    }

    // Curls the buried bucket of `definition` through `soil` for a second while driving, turning and swinging.
    private static Excavator Curling(ExcavatorDefinition definition, ISoilVolume soil, out int cuttingTicks)
    {
        var excavator = new Excavator(definition, GameScene.SpawnPose) { Joints = Buried };
        var input = new ControlInput(Drive: 1, Turn: 1, Swing: 1, 0, 0, Tool: -1);
        cuttingTicks = 0;
        excavator.Dig(soil, Dt);
        for (var i = 0; i < 60; i++)
        {
            excavator.Update(input, Dt, Area);
            excavator.Dig(soil, Dt);
            cuttingTicks += excavator.IsCutting ? 1 : 0;
        }

        return excavator;
    }
}
