using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Soil;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ToolContactTests
{
    private const float Dt = 1f / 60;
    private const float Degrees = MathF.PI / 180;
    private const float DepthTolerance = 1e-5f;
    private static readonly PlayArea Area = new(64);

    // The boom 20° down, the stick at −115° and the bucket straight along it: the bucket is about 2 m underground.
    private static readonly JointAngles Buried = new(0, -20 * Degrees, -115 * Degrees, 0);

    private static readonly ControlInput Lower = new(0, 0, 0, Boom: -1, 0, 0);
    private static readonly ControlInput Raise = new(0, 0, 0, Boom: 1, 0, 0);
    private static readonly ControlInput StickIn = new(0, 0, 0, 0, Stick: -1, 0);

    [TestMethod]
    public void Depth_IsHowFarTheLowestOutlinePointLiesBelowTheSurface()
    {
        var soil = new HeightfieldSoil();
        var outline = BuiltInParts.Bucket.Digging.Outline;

        // Upright, the opening edge (0.3 m below the pin) is the lowest point; turned by 90°, the top behind the pin.
        Assert.AreEqual(0.1f, ToolContact.Depth(soil, outline, Matrix4x4.CreateTranslation(0, 0.2f, 0)), DepthTolerance);
        Assert.AreEqual(0.1f, ToolContact.Depth(soil, outline, Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(3, 0, 2)), DepthTolerance);
        Assert.AreEqual(0f, ToolContact.Depth(soil, outline, Matrix4x4.CreateTranslation(0, 0.5f, 0)), "Above the soil.");
        Assert.AreEqual(0f, ToolContact.Depth(soil, [], Matrix4x4.Identity), "Without an outline.");
    }

    [TestMethod]
    public void Depth_FollowsTheSurfaceUnderEveryOutlinePoint()
    {
        // The surface rises 0.5 m per meter along +Z, so the side plate at +Z (0.5 m out) is 0.5 m deeper.
        var soil = new HeightfieldSoil(surface: static (_, z) => 0.5f * z);
        var outline = BuiltInParts.Bucket.Digging.Outline;

        var depth = ToolContact.Depth(soil, outline, Matrix4x4.CreateTranslation(0, 0.5f, 0));

        Assert.AreEqual(0.05f, depth, DepthTolerance, "0.25 m − (0.5 m − 0.3 m) at the opening edge on the +Z plate.");
        Assert.ThrowsExactly<ArgumentNullException>(() => ToolContact.Depth(null!, outline, Matrix4x4.Identity));
        Assert.ThrowsExactly<ArgumentNullException>(() => ToolContact.Depth(soil, null!, Matrix4x4.Identity));
    }

    [TestMethod]
    public void LoweringTheBoom_WithTheBucketBackFirst_StopsAtThePushDepth()
    {
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose);
        var volume = soil.TotalVolume;

        var deepest = Run(excavator, soil, Lower, 180);

        Assert.IsLessThanOrEqualTo(DigTuning.MaxPushDepth + DepthTolerance, deepest);
        Assert.IsGreaterThan(DigTuning.MaxPushDepth - 0.01f, excavator.ToolDepth, "The bucket rests on the soil.");
        Assert.AreEqual(0f, excavator.JointSpeeds.Boom, "The blocked boom stops.");
        Assert.IsGreaterThan(excavator.Definition.GetJoint(JointKind.Boom).MinAngle, excavator.Joints.Boom);
        Assert.AreEqual(0.0, excavator.FillVolume);
        Assert.AreEqual(volume, soil.TotalVolume);
    }

    [TestMethod]
    public void PullingTheOpenBucketIn_TooSlowlyToCut_StopsAtThePushDepth()
    {
        var soil = new HeightfieldSoil();
        var excavator = Touching(soil, depth: 0.08f);
        var volume = soil.TotalVolume;

        // 1.5 % of the stick's speed moves the teeth at about 4 cm/s, below the cutting speed.
        var deepest = Run(excavator, soil, StickIn with { Stick = -0.015f }, 600);

        Assert.IsLessThanOrEqualTo(DigTuning.MaxPushDepth + DepthTolerance, deepest);
        Assert.IsGreaterThan(DigTuning.MaxPushDepth - 0.01f, deepest, "The stick did push the bucket onto the soil.");
        Assert.AreEqual(0.0, excavator.FillVolume);
        Assert.AreEqual(volume, soil.TotalVolume);
    }

    [TestMethod]
    public void PullingTheOpenBucketIn_FastEnough_Cuts()
    {
        var soil = new HeightfieldSoil();
        var excavator = Touching(soil);
        var volume = soil.TotalVolume;
        var cuttingTicks = 0;

        var deepest = Run(excavator, soil, StickIn, 180, () => cuttingTicks += excavator.IsCutting ? 1 : 0);

        Assert.IsGreaterThan(0, cuttingTicks);
        Assert.IsGreaterThan(0.05, excavator.FillVolume, "Its opening leading, the bucket takes soil in.");
        Assert.IsGreaterThan(DigTuning.MaxPushDepth, deepest, "A cutting bucket is not held at the push depth.");
        Assert.AreEqual(volume, soil.TotalVolume + excavator.FillVolume, 1e-6);
    }

    [TestMethod]
    [DataRow(-1f, 0f, 0f, DisplayName = "lower")]
    [DataRow(0f, -1f, 0f, DisplayName = "stick in")]
    public void PullingAFullBucketThroughTheSoil_EdgeFirst_SlicesOnAndRemovesNothing(float boom, float stick, float tool)
    {
        var soil = new HeightfieldSoil();
        var cup = BuiltInParts.Bucket with { Id = "cup", Capacity = 0.001f };
        var excavator = Full(soil, cup);
        var volume = soil.TotalVolume;
        var slowest = 1f;

        var deepest = Run(excavator, soil, new ControlInput(0, 0, 0, boom, stick, tool), 180, () => slowest = MathF.Min(slowest, excavator.DigResistance));

        Assert.IsGreaterThan(DigTuning.MaxPushDepth + 0.05f, deepest, "A full bucket that leads with its edge finishes the stroke.");
        Assert.IsLessThan(1f, slowest, "The soil still resists it.");
        Assert.AreEqual(volume, soil.TotalVolume, "A full bucket removes no soil.");
        Assert.AreEqual(cup.Capacity, excavator.FillVolume, 1e-9);
        Assert.IsFalse(excavator.IsCutting);
    }

    [TestMethod]
    public void PullingAFullBucketIn_TooSlowlyToSlice_StopsAtThePushDepth()
    {
        var soil = new HeightfieldSoil();
        var cup = BuiltInParts.Bucket with { Id = "cup", Capacity = 0.001f };
        var excavator = Full(soil, cup);
        var volume = soil.TotalVolume;

        var deepest = Run(excavator, soil, StickIn with { Stick = -0.015f }, 600);

        Assert.IsLessThanOrEqualTo(DigTuning.MaxPushDepth + DepthTolerance, deepest);
        Assert.AreEqual(volume, soil.TotalVolume, "A full bucket removes no soil.");
    }

    [TestMethod]
    public void RaisingABuriedBucket_IsNotLimited()
    {
        var soil = new HeightfieldSoil();
        var buried = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = Buried };
        var free = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = Buried };
        var depth = float.PositiveInfinity;

        for (var i = 0; i < 60; i++)
        {
            buried.Update(Raise, Dt, Area, soil);
            free.Update(Raise, Dt, Area);
            Assert.IsLessThan(depth, buried.ToolDepth, $"Tick {i}: out of the soil.");
            depth = buried.ToolDepth;
        }

        Assert.AreEqual(free.Joints, buried.Joints);
        Assert.AreEqual(free.JointSpeeds, buried.JointSpeeds);
    }

    [TestMethod]
    public void Swinging_IntoTheSoil_IsNeverBlocked()
    {
        // A 1.5 m high bank to the right of the bucket (the tracks stand on the flat part).
        var soil = new HeightfieldSoil(surface: static (_, z) => z > 3 ? 1.5f : 0f);
        var excavator = Touching(soil);
        var free = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose) { Joints = excavator.Joints };
        var swingRight = new ControlInput(0, 0, Swing: -1, 0, 0, 0);

        var deepest = Run(excavator, soil, swingRight, 60);
        for (var i = 0; i < 60; i++)
        {
            free.Update(swingRight, Dt, Area);
        }

        Assert.IsGreaterThan(DigTuning.MaxPushDepth, deepest, "The bucket swung into the bank.");
        Assert.AreEqual(free.Joints.Swing, excavator.Joints.Swing);
        Assert.AreEqual(free.JointSpeeds.Swing, excavator.JointSpeeds.Swing);
    }

    [TestMethod]
    public void Driving_WithTheToolDeeperThanThePushDepth_StopsAtOnce()
    {
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose);
        var forward = new ControlInput(Drive: 1, Turn: 1, 0, 0, 0, 0);
        Run(excavator, soil, forward, 30);
        Assert.IsGreaterThan(1f, excavator.Drive.Speed, "Faster than braking could stop in a step.");
        excavator.Joints = Buried;
        excavator.Dig(soil, Dt);
        Assert.IsGreaterThan(DigTuning.MaxPushDepth, excavator.ToolDepth);

        excavator.Update(forward, Dt, Area, soil);

        Assert.AreEqual(0f, excavator.Drive.Speed);
        Assert.AreEqual(0f, excavator.Drive.YawRate);
    }

    [TestMethod]
    public void Driving_WhileTheToolCuts_StopsAtOnce()
    {
        var soil = new HeightfieldSoil();
        var excavator = Touching(soil);
        Run(excavator, soil, new ControlInput(Drive: 1, 0, 0, 0, 0, 0), 30);
        Assert.IsGreaterThan(1f, excavator.Drive.Speed);

        Run(excavator, soil, new ControlInput(Drive: 1, 0, 0, 0, Stick: -1, 0), 60, until: () => excavator.IsCutting);
        Assert.IsTrue(excavator.IsCutting);
        excavator.Update(new ControlInput(Drive: 1, 0, 0, 0, Stick: -1, 0), Dt, Area, soil);

        Assert.AreEqual(0f, excavator.Drive.Speed);
    }

    [TestMethod]
    public void ToolDepth_OfAToolThatDoesNotDig_IsZero()
    {
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(tool: new NonDiggingTool()), GameScene.SpawnPose) { Joints = Buried };

        excavator.Update(Lower, Dt, Area, soil);
        excavator.Dig(soil, Dt);

        Assert.AreEqual(0f, excavator.ToolDepth);
        Assert.AreNotEqual(Buried.Boom, excavator.Joints.Boom, "Nothing stops it.");
    }

    [TestMethod]
    public void ToolChange_UsesTheNewToolsOutline()
    {
        var soil = new HeightfieldSoil();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), GameScene.SpawnPose);
        Run(excavator, soil, Lower, 120);

        excavator.ChangeTool(BuiltInParts.DitchBucket);
        excavator.Dig(soil, Dt);

        Assert.AreEqual(
            ToolContact.Depth(soil, BuiltInParts.DitchBucket.Digging.Outline, excavator.Transforms[ComponentKind.Tool]),
            excavator.ToolDepth);
    }

    [TestMethod]
    public void SameInputSequence_GivesTheSameJointsDepthFillResistanceAndSoilBitForBit()
    {
        var first = Replay();
        var second = Replay();

        Assert.AreEqual(first.Joints, second.Joints);
        Assert.AreEqual(first.Depths.Count, second.Depths.Count);
        CollectionAssert.AreEqual(first.Depths, second.Depths);
        CollectionAssert.AreEqual(first.Fills, second.Fills);
        CollectionAssert.AreEqual(first.Resistances, second.Resistances);
        CollectionAssert.AreEqual(first.Heights, second.Heights);
        Assert.IsTrue(first.Depths.Exists(depth => depth > 0), "The sequence touches the soil.");
        Assert.IsTrue(first.Fills.Exists(fill => fill > 0), "It digs.");
        Assert.IsTrue(first.Resistances.Exists(resistance => resistance < 1), "The soil slows the arm.");
    }

    // Plays a scripted dig (approach, push, cut, carry, dump, push again) in a new scene; returns the final joint angles,
    // the tool depth, fill and dig resistance after every tick and every soil height.
    private static (JointAngles Joints, List<float> Depths, List<double> Fills, List<float> Resistances, double[] Heights) Replay()
    {
        var scene = new GameScene();
        var depths = new List<float>();
        var fills = new List<double>();
        var resistances = new List<float>();
        (ControlInput Controls, int Ticks)[] script =
        [
            (new(0, 0, 0, 0, Stick: 1, 0), 40),
            (new(0, 0, 0, 0, 0, Tool: 0.7f), 25),
            (new(0, 0, 0, Boom: -1, 0, 0), 60),
            (new(0, 0, 0, Boom: -0.5f, Stick: -1, Tool: -0.3f), 40),
            (new(0, 0, 0, Boom: 1, 0, Tool: -1), 50),
            (new(0, 0, Swing: 1, 0, 0, 0), 90),
            (new(0, 0, 0, 0, 0, Tool: 1), 120),
            (new(Drive: 0.5f, 0, Swing: -1, Boom: -1, 0, 0), 120),
        ];
        var tick = 0L;
        foreach (var (controls, ticks) in script)
        {
            for (var i = 0; i < ticks; i++)
            {
                scene.Update(new GameTime(tick++, Dt), controls);
                depths.Add(scene.Excavator.ToolDepth);
                fills.Add(scene.Excavator.FillVolume);
                resistances.Add(scene.Excavator.DigResistance);
            }
        }

        var soil = (HeightfieldSoil)scene.Soil;
        var samples = soil.Layout.Samples;
        var heights = new double[samples * samples];
        for (var j = 0; j < samples; j++)
        {
            for (var i = 0; i < samples; i++)
            {
                heights[(j * samples) + i] = soil.GetHeight(i, j);
            }
        }

        return (scene.Excavator.Joints, depths, fills, resistances, heights);
    }

    // An excavator on `soil` with the stick out, the bucket opened a little and the boom lowered until the teeth just
    // touch the soil (`depth` deep); its opening faces back toward the machine.
    private static Excavator Touching(HeightfieldSoil soil, ITool? tool = null, float depth = 0.01f)
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(tool: tool), GameScene.SpawnPose);
        var outline = excavator.Definition.Tool.Digging!.Outline;
        var above = 60 * Degrees;
        var below = -45 * Degrees;
        for (var k = 0; k < 40; k++)
        {
            var middle = (above + below) / 2;
            excavator.Joints = new JointAngles(0, middle, -1.3f, -1.0f);
            if (ToolContact.Depth(soil, outline, excavator.Transforms[ComponentKind.Tool]) <= depth)
            {
                above = middle;
            }
            else
            {
                below = middle;
            }
        }

        excavator.Joints = new JointAngles(0, above, -1.3f, -1.0f);
        excavator.Dig(soil, Dt);
        Assert.AreEqual(depth, excavator.ToolDepth, 1e-3f, "The teeth touch the soil.");
        return excavator;
    }

    // An excavator whose small `cup` filled with its first cut while its teeth just touch `soil` (see Touching).
    private static Excavator Full(HeightfieldSoil soil, Bucket cup)
    {
        var excavator = Touching(soil, cup);
        Run(excavator, soil, StickIn, 60, until: () => !excavator.Load.HasRoom(cup));
        Assert.AreEqual(cup.Capacity, excavator.FillVolume, 1e-9, "Full after its first cut.");
        Assert.IsLessThanOrEqualTo(DigTuning.MaxPushDepth, excavator.ToolDepth, "Still in contact.");
        return excavator;
    }

    // Runs `excavator` like the scene does (move, then dig) for at most `ticks` steps or until `until`; returns the
    // deepest tool depth seen.
    private static float Run(Excavator excavator, ISoilVolume soil, ControlInput controls, int ticks, Action? tick = null, Func<bool>? until = null)
    {
        var deepest = 0f;
        for (var i = 0; i < ticks && !(until?.Invoke() ?? false); i++)
        {
            excavator.Update(controls, Dt, Area, soil);
            excavator.Dig(soil, Dt);
            deepest = MathF.Max(deepest, excavator.ToolDepth);
            tick?.Invoke();
        }

        return deepest;
    }
}
