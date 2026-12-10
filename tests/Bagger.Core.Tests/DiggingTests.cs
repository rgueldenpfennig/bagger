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
    private static readonly ControlInput StickOut = new(0, 0, 0, 0, Stick: 1, 0);
    private static readonly ControlInput StickIn = new(0, 0, 0, 0, Stick: -1, 0);
    private static readonly ControlInput Curl = new(0, 0, 0, 0, 0, Tool: -1);
    private static readonly ControlInput Raise = new(0, 0, 0, Boom: 1, 0, 0);
    private static readonly ControlInput RaiseAndCurl = new(0, 0, 0, Boom: 1, 0, Tool: -1);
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

        Fill(scene, () => Assert.AreEqual(start, scene.Soil.TotalVolume + scene.Excavator.FillVolume, 1e-6, "Soil + tool volume while digging."));
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, scene.Excavator.FillVolume, 1e-6, "Pulling the open bucket through the soil fills it.");
        Assert.IsLessThan(start, scene.Soil.TotalVolume);
        Assert.AreEqual(start, scene.Soil.TotalVolume + scene.Excavator.FillVolume, 1e-6);
        var hole = scene.Excavator.ToolTip;
        Run(RaiseAndCurl, 60);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, scene.Excavator.FillVolume, 1e-6, "Curled while raised out of the soil, it holds its soil.");
        Run(SwingLeft, 120);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, scene.Excavator.FillVolume, 1e-6, "A curled bucket holds its soil while carried.");
        var pile = Vector3.Zero;
        for (var i = 0; i < 180; i++)
        {
            Run(Dump, 1);
            pile = scene.Excavator.IsHoldingSoil ? scene.Excavator.ToolTip : pile;
        }

        Assert.AreEqual(0.0, scene.Excavator.FillVolume, "Dumping empties it.");
        Assert.AreEqual(start, scene.Soil.TotalVolume, 1e-6);
        Assert.IsGreaterThan(0.05f, scene.Soil.SurfaceHeight(pile.X, pile.Z), "The soil forms a pile where the bucket poured it.");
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
        for (var i = 0; i < 300; i++)
        {
            scene.Update(new GameTime(i, Dt), i < 60 ? Raise : Dump);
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
        Approach(scene);
        var touching = shell.Snapshot();
        Until(scene, StickIn, () => scene.Excavator.IsCutting);

        var cutting = shell.Snapshot();

        Assert.AreEqual(0.0, empty.ToolFill);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, empty.ToolCapacity!.Value, 1e-6);
        Assert.IsFalse(empty.IsCutting);
        Assert.AreEqual(0f, empty.ToolDepth!.Value, "The bucket starts above the soil.");
        Assert.IsGreaterThan(0f, touching.ToolDepth!.Value, "Its teeth touch the soil.");
        Assert.AreEqual(scene.Excavator.ToolDepth, cutting.ToolDepth!.Value);
        Assert.IsGreaterThan(0.0, cutting.ToolFill!.Value);
        Assert.IsTrue(cutting.IsCutting);
    }

    [TestMethod]
    public void Snapshot_WithoutAScene_HasNoToolDepth()
    {
        var shell = new GameShell(new GameScene(), new FakeGraphicsDevice(), new FixedTimestep(Dt, maxFrameSeconds: 1));

        Assert.IsNull(shell.Snapshot().ToolDepth);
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

    // The approach of a realistic dig: the stick out, the bucket opened a little, the boom lowered until the teeth touch.
    internal static void Approach(GameScene scene)
    {
        Until(scene, StickOut, () => scene.Excavator.Joints.Stick > -1.3f);
        Until(scene, Dump, () => scene.Excavator.Joints.Tool > -1.0f);
        Until(scene, Lower, () => scene.Excavator.ToolDepth > 0);
    }

    // A realistic dig into the flat soil of `scene`: the approach, then the stick pulls the open bucket in through the
    // soil, its opening leading, until it is full. `tick` runs after every step.
    private static void Fill(GameScene scene, Action? tick = null)
    {
        Approach(scene);
        Until(scene, StickIn, () => scene.Excavator.FillVolume >= BuiltInParts.Bucket.Capacity - 1e-9, tick);
    }

    // Steps `scene` under `controls` until `done` (at most ten seconds).
    private static void Until(GameScene scene, ControlInput controls, Func<bool> done, Action? tick = null)
    {
        for (var i = 0; !done(); i++)
        {
            Assert.IsLessThan(600, i, "Not reached within ten seconds.");
            scene.Update(new GameTime(i, Dt), controls);
            tick?.Invoke();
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
