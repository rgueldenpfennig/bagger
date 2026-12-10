using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class DigForceTests
{
    private const float Dt = 1f / 60;

    // Cutting speeds from a stalled arm to the stick's top speed at the teeth (45°/s at about 3.9 m).
    private static readonly float[] Speeds = [0f, 1f, 2f, 3f];

    private static readonly float BucketWidth = BuiltInParts.Bucket.Digging.CuttingWidth;

    [TestMethod]
    public void Cutting_GrowsWithDepthWidthAndSpeed()
    {
        var force = DigForce.Cutting(BucketWidth, 0.3f, 1f);

        Assert.IsGreaterThan(force, DigForce.Cutting(BucketWidth, 0.4f, 1f), "Deeper.");
        Assert.IsGreaterThan(force, DigForce.Cutting(BucketWidth * 2, 0.3f, 1f), "Wider.");
        Assert.IsGreaterThan(force, DigForce.Cutting(BucketWidth, 0.3f, 2f), "Faster.");
        Assert.AreEqual(2 * force, DigForce.Cutting(BucketWidth * 2, 0.3f, 1f), 1e-2f, "In proportion to the width.");
    }

    [TestMethod]
    public void Cutting_FollowsTheSimplifiedEarthmovingEquation()
    {
        const float Width = 0.9f;
        const float Depth = 0.25f;
        const float Speed = 1.5f;
        var expected = Width
            * ((DigTuning.SoilUnitWeight * Depth * Depth * DigTuning.WeightFactor) + (DigTuning.SoilCohesion * Depth * DigTuning.CohesionFactor))
            * (1 + (DigTuning.SpeedFactor * Speed));

        Assert.AreEqual(expected, DigForce.Cutting(Width, Depth, Speed), 1e-2f);
    }

    [TestMethod]
    public void Cutting_WithoutDepthOrWidth_IsZero_AndNegativeInputsCountAsZero()
    {
        Assert.AreEqual(0f, DigForce.Cutting(BucketWidth, 0, 1));
        Assert.AreEqual(0f, DigForce.Cutting(0, 0.3f, 1));
        Assert.AreEqual(0f, DigForce.Cutting(-1, 0.3f, 1));
        Assert.AreEqual(0f, DigForce.Cutting(BucketWidth, -0.3f, 1));
        Assert.AreEqual(DigForce.Cutting(BucketWidth, 0.3f, 0), DigForce.Cutting(BucketWidth, 0.3f, -2), "Moving backward is not faster.");
    }

    [TestMethod]
    public void SpeedScale_IsOneMinusTheShareOfTheHydraulicLimit()
    {
        Assert.AreEqual(1f, DigForce.SpeedScale(0, 100_000));
        Assert.AreEqual(0.75f, DigForce.SpeedScale(25_000, 100_000), 1e-6f);
        Assert.AreEqual(0f, DigForce.SpeedScale(100_000, 100_000), "Stalls at the limit.");
        Assert.AreEqual(0f, DigForce.SpeedScale(250_000, 100_000), "And beyond it.");
        Assert.AreEqual(1f, DigForce.SpeedScale(250_000, float.PositiveInfinity), "Without a limit nothing slows.");
    }

    [TestMethod]
    [DataRow(JointKind.Boom)]
    [DataRow(JointKind.Stick)]
    [DataRow(JointKind.Tool)]
    public void SpeedScale_OfTheBuiltInJoints_KeepsAShallowScrapeFast_SlowsAMediumCut_AndStallsAnOverDeepOne(JointKind kind)
    {
        var limit = ExcavatorDefinitionTests.Default().GetJoint(kind).Motion.MaxForce;
        var opening = BuiltInParts.Bucket.Digging.OpeningLength;

        foreach (var speed in Speeds)
        {
            Assert.IsGreaterThanOrEqualTo(0.9f, Scale(0.05f, speed), $"A 5 cm scrape at {speed} m/s.");
            Assert.IsInRange(0.3f, 0.7f, Scale(0.3f, speed), $"A 0.3 m cut at {speed} m/s.");
            Assert.IsLessThanOrEqualTo(0.1f, Scale(opening, speed), $"A cut as deep as the opening at {speed} m/s.");
        }

        float Scale(float depth, float speed) => DigForce.SpeedScale(DigForce.Cutting(BucketWidth, depth, speed), limit);
    }

    [TestMethod]
    public void BuiltInJoints_HaveTheSpecSheetDiggingForces_AndTheSwingNone()
    {
        var definition = ExcavatorDefinitionTests.Default();

        Assert.AreEqual(BuiltInParts.BucketDiggingForce, definition.GetJoint(JointKind.Tool).Motion.MaxForce);
        Assert.AreEqual(BuiltInParts.StickDiggingForce, definition.GetJoint(JointKind.Stick).Motion.MaxForce);
        Assert.AreEqual(BuiltInParts.BucketDiggingForce, definition.GetJoint(JointKind.Boom).Motion.MaxForce);
        Assert.AreEqual(float.PositiveInfinity, definition.GetJoint(JointKind.Swing).Motion.MaxForce);
        Assert.AreEqual(float.PositiveInfinity, new JointMotion(1, 1).MaxForce, "No limit unless one is given.");
    }

    [TestMethod]
    public void TheDitchBucket_MeetsMoreResistanceThanTheBucketAtTheSameDepth()
    {
        var ditch = BuiltInParts.DitchBucket.Digging.CuttingWidth;

        Assert.IsGreaterThan(BucketWidth, ditch);
        Assert.IsGreaterThan(DigForce.Cutting(BucketWidth, 0.2f, 1), DigForce.Cutting(ditch, 0.2f, 1));
        Assert.IsLessThan(
            DigForce.SpeedScale(DigForce.Cutting(BucketWidth, 0.2f, 1), BuiltInParts.StickDiggingForce),
            DigForce.SpeedScale(DigForce.Cutting(ditch, 0.2f, 1), BuiltInParts.StickDiggingForce));
    }

    [TestMethod]
    public void Ease_FollowsTheTimeConstant()
    {
        var scale = 1f;
        var ticks = (int)MathF.Round(DigTuning.ResistanceTimeConstant / Dt);
        for (var i = 0; i < ticks; i++)
        {
            scale = DigForce.Ease(scale, 0, Dt);
        }

        Assert.AreEqual(MathF.Exp(-1), scale, 0.02f, "After one time constant, 1/e of the way is left.");
    }

    [TestMethod]
    public void Ease_ChangesByAtMostTwentyPercentagePointsPerStep()
    {
        Assert.AreEqual(0.8f, DigForce.Ease(1, 0, 0.5f), 1e-6f, "A long step is capped.");
        Assert.AreEqual(0.2f, DigForce.Ease(0, 1, 0.5f), 1e-6f);
        var scale = 1f;
        for (var i = 0; i < 60; i++)
        {
            var next = DigForce.Ease(scale, 0, Dt);
            Assert.IsLessThanOrEqualTo(DigTuning.MaxResistanceStep, scale - next);
            scale = next;
        }
    }

    [TestMethod]
    public void Ease_FromAStall_IsBackAtOneWithinHalfASecond()
    {
        var scale = 0f;
        var ticks = 0;
        while (scale < 1)
        {
            scale = DigForce.Ease(scale, 1, Dt);
            ticks++;
        }

        Assert.IsLessThanOrEqualTo(30, ticks);
        Assert.AreEqual(1f, scale, "It arrives exactly.");
        Assert.AreEqual(0.5f, DigForce.Ease(0.5f, 0.5f, Dt), "At its target it stays.");
    }

    [TestMethod]
    public void DepthOfCut_IsTheCuttingEdgesDepth_AtMostTheOpeningsLength()
    {
        var soil = new HeightfieldSoil();
        var tool = BuiltInParts.Bucket;
        var digging = tool.Digging;
        var facing = ToolLoadTests.Facing(Vector3.Zero);
        var tip = Vector3.Transform(tool.TipPosition, facing);

        Assert.AreEqual(0.3f, DigForce.DepthOfCut(soil, tool, digging, At(-0.3f)), 1e-5f);
        Assert.AreEqual(0f, DigForce.DepthOfCut(soil, tool, digging, At(0.2f)), "Above the soil.");
        Assert.AreEqual(digging.OpeningLength, DigForce.DepthOfCut(soil, tool, digging, At(-3f)), "No thicker than the opening.");
        Assert.ThrowsExactly<ArgumentNullException>(() => DigForce.DepthOfCut(null!, tool, digging, facing));
        Assert.ThrowsExactly<ArgumentNullException>(() => DigForce.DepthOfCut(soil, null!, digging, facing));
        Assert.ThrowsExactly<ArgumentNullException>(() => DigForce.DepthOfCut(soil, tool, null!, facing));

        Matrix4x4 At(float height) => facing * Matrix4x4.CreateTranslation(0, height - tip.Y, 0);
    }

    [TestMethod]
    public void DepthOfCut_MeasuresFromTheSoilAheadOfTheEdge()
    {
        // A cut already lowered the soil up to the edge (x < −0.1), but not the soil in front of it (+X).
        var soil = new HeightfieldSoil(surface: static (x, _) => x < -0.1f ? -0.2f : 0f);
        var tool = BuiltInParts.Bucket;
        var edge = new Vector3(-0.25f, -0.3f, 0);
        var forward = Place(ToolLoadTests.Facing(Vector3.Zero));
        var backward = Place(ToolLoadTests.Facing(Vector3.Zero) * Matrix4x4.CreateRotationY(MathF.PI));

        Assert.AreEqual(0.3f, DigForce.DepthOfCut(soil, tool, tool.Digging, forward), 1e-5f, "The untouched surface ahead.");
        Assert.AreEqual(0.1f, DigForce.DepthOfCut(soil, tool, tool.Digging, backward), 1e-5f, "Facing the lowered side, the surface above the edge.");

        // `rotation` moved so that the cutting edge lies at `edge`.
        Matrix4x4 Place(Matrix4x4 rotation) => rotation * Matrix4x4.CreateTranslation(edge - Vector3.Transform(tool.TipPosition, rotation));
    }

    [TestMethod]
    public void ToolDigging_GivesTheCuttingWidthAndTheOpeningsLength()
    {
        var digging = BuiltInParts.Bucket.Digging;
        var profile = BuiltInParts.Bucket.Profile;

        Assert.AreEqual(BuiltInParts.Bucket.Width - (2 * BucketProfile.PlateThickness), digging.CuttingWidth, 1e-6f, "Between the side plates.");
        Assert.AreEqual(Vector2.Distance(profile.OpeningEdge, profile.Tip), digging.OpeningLength, 1e-6f);
    }
}
