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

    // The stick out and the bucket opened, as when a realistic dig lowers it onto the soil (see Fill).
    private static readonly JointAngles Opened = new(0, 15 * Degrees, -70 * Degrees, -45 * Degrees);

    private static readonly ControlInput Lower = new(0, 0, 0, Boom: -1, 0, 0);
    private static readonly ControlInput StickOut = new(0, 0, 0, 0, Stick: 1, 0);
    private static readonly ControlInput StickIn = new(0, 0, 0, 0, Stick: -1, 0);
    private static readonly ControlInput Curl = new(0, 0, 0, 0, 0, Tool: -1);
    private static readonly ControlInput Raise = new(0, 0, 0, Boom: 1, 0, 0);
    private static readonly ControlInput RaiseAndCurl = new(0, 0, 0, Boom: 1, 0, Tool: -1);
    private static readonly ControlInput SwingLeft = new(0, 0, Swing: 1, 0, 0, 0);
    private static readonly ControlInput Dump = new(0, 0, 0, 0, 0, Tool: 1);
    private static readonly ControlInput Open = Dump;
    private static readonly ControlInput StickInAndCurl = new(0, 0, 0, 0, Stick: -1, Tool: -0.5f);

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

        var hole = new Vector3(0, float.MaxValue, 0);
        Fill(scene, () =>
        {
            Assert.AreEqual(start, scene.Soil.TotalVolume + scene.Excavator.FillVolume, 1e-6, "Soil + tool volume while digging.");
            hole = scene.Excavator.IsCutting && scene.Excavator.ToolTip.Y < hole.Y ? scene.Excavator.ToolTip : hole;
        });
        var filled = scene.Excavator.FillVolume;
        Assert.IsGreaterThan(0.6 * BuiltInParts.Bucket.Capacity, filled, "Pulling the open bucket through the soil fills most of it.");
        Assert.IsLessThan(start, scene.Soil.TotalVolume);
        Assert.AreEqual(start, scene.Soil.TotalVolume + scene.Excavator.FillVolume, 1e-6);
        Run(RaiseAndCurl, 60);
        Assert.AreEqual(filled, scene.Excavator.FillVolume, 1e-6, "Curled while raised out of the soil, it holds its soil.");
        Run(SwingLeft, 120);
        Assert.AreEqual(filled, scene.Excavator.FillVolume, 1e-6, "A curled bucket holds its soil while carried.");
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
    public void Cutting_SlowsOnlyTheJointsThatPushTheCut_NeverTheSwing_AndStopsTheDrive()
    {
        // A bucket too large to fill curls through the soil, buried deeper than its opening: the curl stalls, while the
        // machine tries to drive and swings.
        var definition = ExcavatorDefinitionTests.Default(tool: BuiltInParts.Bucket with { Id = "huge", Capacity = 1000 });
        var input = new ControlInput(Drive: 1, Turn: 1, Swing: 1, 0, 0, Tool: -1);
        var soil = new HeightfieldSoil();
        var cutting = new Excavator(definition, GameScene.SpawnPose) { Joints = Buried };
        var free = new Excavator(definition, GameScene.SpawnPose) { Joints = Buried };
        cutting.Dig(soil, Dt);
        var cutTicks = 0;
        for (var i = 0; i < 40; i++)
        {
            cutting.Update(input, Dt, Area);
            cutting.Dig(soil, Dt);
            free.Update(input, Dt, Area);
            cutTicks += cutting.IsCutting ? 1 : 0;
            Assert.AreEqual(1f, cutting.SpeedScale(JointKind.Boom), $"Tick {i}: the boom does not move.");
            Assert.AreEqual(1f, cutting.SpeedScale(JointKind.Swing));
            Assert.AreEqual(free.JointSpeeds.Swing, cutting.JointSpeeds.Swing, "The swing is not slowed.");
        }

        Assert.IsGreaterThan(0, cutTicks);
        Assert.AreEqual(cutting.Definition.Tool.Digging!.OpeningLength, cutting.Load.DepthOfCut, 1e-6f, "Deeper than the opening.");
        Assert.IsLessThanOrEqualTo(0.1f, cutting.SpeedScale(JointKind.Tool), "The curl stalls.");
        Assert.AreEqual(cutting.SpeedScale(JointKind.Tool), cutting.DigResistance);
        Assert.IsLessThan(MathF.Abs(free.JointSpeeds.Tool) * 0.2f, MathF.Abs(cutting.JointSpeeds.Tool));
        Assert.AreEqual(0f, cutting.Drive.Speed, "The machine cannot drive while it cuts.");
        Assert.AreEqual(0f, cutting.Drive.YawRate);
        Assert.IsGreaterThan(0f, free.Drive.Speed);
    }

    [TestMethod]
    [DataRow(1f, 0f, 0f, DisplayName = "raise the boom")]
    [DataRow(0f, 1f, 0f, DisplayName = "stick out")]
    [DataRow(0f, 0f, 1f, DisplayName = "open")]
    public void Cutting_JointsThatMoveTheToolOutOfTheSoil_AreNotSlowed(float boom, float stick, float tool)
    {
        // The opened bucket with its teeth 0.3 m deep: raising lifts it out, the stick pushed out and opening move its
        // cutting edge back first.
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = Opened };
        var soil = new HeightfieldSoil(surface: (_, _) => excavator.ToolTip.Y + 0.3f);
        excavator.Dig(soil, Dt);
        Assert.AreEqual(0.3f, excavator.Load.DepthOfCut, 1e-4f);
        Assert.IsGreaterThan(0f, excavator.CuttingForce, "The cutting edge is in the soil.");

        excavator.Update(new ControlInput(0, 0, 0, boom, stick, tool), Dt, Area);

        Assert.AreEqual(1f, excavator.DigResistance);
    }

    [TestMethod]
    [DataRow(-1f, 0f, 0f, DisplayName = "lower the boom")]
    [DataRow(0f, -1f, 0f, DisplayName = "stick in")]
    [DataRow(0f, 0f, -1f, DisplayName = "curl")]
    public void Cutting_JointsThatDriveTheEdgeIntoTheSoil_AreSlowed(float boom, float stick, float tool)
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = Opened };
        var soil = new HeightfieldSoil(surface: (_, _) => excavator.ToolTip.Y + 0.3f);
        excavator.Dig(soil, Dt);
        var input = new ControlInput(0, 0, 0, boom, stick, tool);
        var kind = boom != 0 ? JointKind.Boom : stick != 0 ? JointKind.Stick : JointKind.Tool;

        excavator.Update(input, Dt, Area);

        Assert.IsLessThan(1f, excavator.SpeedScale(kind));
        Assert.AreEqual(excavator.SpeedScale(kind), excavator.DigResistance, "The other joints are not slowed.");
    }

    [TestMethod]
    [DataRow(-1f, 0f, DisplayName = "stick in")]
    [DataRow(-1f, -0.5f, DisplayName = "stick in and curl")]
    public void FullBucket_FinishesTheStrokeThroughTheSoil_WithoutTakingMore(float stick, float tool)
    {
        // A small bucket with its teeth 0.3 m deep fills early in the stroke, while the stick still pulls it deeper: the
        // stroke carries on through the soil and brings it out, without the boom.
        var cup = BuiltInParts.Bucket with { Id = "cup", Capacity = 0.05f };
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(tool: cup), GameScene.SpawnPose) { Joints = Opened };
        var soil = new HeightfieldSoil(surface: (_, _) => excavator.ToolTip.Y + 0.3f);
        excavator.Dig(soil, Dt);
        var input = new ControlInput(0, 0, 0, 0, stick, tool);
        var start = soil.TotalVolume;
        var full = -1;
        var deepest = 0f;
        var ticks = 0;
        for (; ticks < 600 && (full < 0 || excavator.ToolDepth > 0); ticks++)
        {
            excavator.Update(input, Dt, Area, soil);
            excavator.Dig(soil, Dt);
            Assert.AreEqual(start, soil.TotalVolume + excavator.FillVolume, 1e-6, $"Tick {ticks}: soil + tool volume.");
            full = full < 0 && !excavator.Load.HasRoom(cup) ? ticks : full;
            deepest = full >= 0 ? MathF.Max(deepest, excavator.ToolDepth) : deepest;
        }

        Assert.IsGreaterThanOrEqualTo(0, full, "It filled.");
        Assert.IsGreaterThan(DigTuning.MaxPushDepth, deepest, "Full deep in the soil.");
        Assert.AreEqual(0f, excavator.ToolDepth, $"Out of the soil after {ticks} ticks.");
        Assert.AreEqual(cup.Capacity, excavator.FillVolume, 1e-6, "Full, and no more.");
    }

    [TestMethod]
    public void Resistance_AfterTheCut_IsBackAtFullSpeedWithinHalfASecond()
    {
        var definition = ExcavatorDefinitionTests.Default(tool: BuiltInParts.Bucket with { Id = "huge", Capacity = 1000 });
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(definition, GameScene.SpawnPose) { Joints = Buried };
        excavator.Dig(soil, Dt);
        for (var i = 0; i < 30; i++)
        {
            excavator.Update(Curl, Dt, Area);
            excavator.Dig(soil, Dt);
        }

        Assert.AreEqual(0f, excavator.DigResistance, "Stalled.");
        var previous = excavator.DigResistance;
        for (var i = 0; i < 30; i++)
        {
            excavator.Update(Raise, Dt, Area, soil);
            excavator.Dig(soil, Dt);
            Assert.IsLessThanOrEqualTo(DigTuning.MaxResistanceStep + 1e-6f, excavator.DigResistance - previous, $"Tick {i}: eases back.");
            previous = excavator.DigResistance;
        }

        Assert.AreEqual(1f, excavator.DigResistance);
    }

    [TestMethod]
    public void RealisticDig_FillsGraduallyAndSlowsTheArm()
    {
        var scene = new GameScene();
        var cuttingTicks = 0;
        var slowest = 1f;
        var fills = new List<double>();

        Fill(scene, () =>
        {
            cuttingTicks += scene.Excavator.IsCutting ? 1 : 0;
            slowest = MathF.Min(slowest, scene.Excavator.DigResistance);
            fills.Add(scene.Excavator.FillVolume);
        });

        Assert.IsGreaterThan(30, cuttingTicks, "It cuts for more than half a second.");
        Assert.IsLessThan(0.7f, slowest, "The soil slows the arm.");
        Assert.IsGreaterThan(0.05f, slowest, "A stroke of this depth does not stall it.");
        var steps = fills.Zip(fills.Skip(1), (before, after) => after - before).ToList();
        Assert.IsLessThan(0.05, steps.Max(), "No step takes more than a small share of the bucket.");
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
        Assert.AreEqual(1f, empty.DigResistance, "Nothing slows the arm.");
        Assert.AreEqual(scene.Excavator.DigResistance, cutting.DigResistance);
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
        Assert.IsNull(shell.Snapshot().DigResistance);
    }

    /// <summary>An excavator whose bucket curled a few ticks through flat soil: partly filled, not full.</summary>
    internal static Excavator PartlyFilled()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = new(0, 20 * Degrees, -115 * Degrees, -30 * Degrees) };
        var soil = new HeightfieldSoil(surface: (_, _) => excavator.ToolTip.Y + 0.3f);
        excavator.Dig(soil, Dt);
        for (var i = 0; i < 60 && excavator.FillVolume < 0.1; i++)
        {
            excavator.Update(Curl, Dt, Area);
            excavator.Dig(soil, Dt);
        }

        Assert.IsTrue(excavator.IsHoldingSoil);
        Assert.IsLessThan(BuiltInParts.Bucket.Capacity, excavator.FillVolume);
        return excavator;
    }

    // The approach of a realistic dig (the E2E DiggingTests use the same keys): the stick out, the boom lowered until
    // the bucket touches the soil; its opening faces the machine.
    private static void Approach(GameScene scene)
    {
        Until(scene, StickOut, () => scene.Excavator.Joints.Stick > -1.3f);
        Until(scene, Lower, () => scene.Excavator.ToolDepth > 0);
    }

    // A realistic dig into the flat soil of `scene` (the E2E DiggingTests use the same keys): the stick out, the bucket
    // opened, the boom lowered until the teeth touch the soil, then the stick pulls the bucket in while it curls, its
    // opening leading, until it comes out of the soil again. `tick` runs after every step.
    private static void Fill(GameScene scene, Action? tick = null)
    {
        Until(scene, StickOut, () => scene.Excavator.Joints.Stick > -1.3f);
        Until(scene, Open, () => scene.Excavator.Joints.Tool > -0.8f);
        Until(scene, Lower, () => scene.Excavator.ToolDepth > 0);
        Until(scene, StickInAndCurl, () => scene.Excavator.FillVolume > 0 && scene.Excavator.ToolDepth == 0, tick);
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
