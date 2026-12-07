using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ExcavatorKinematicsTests
{
    private const float Degrees = MathF.PI / 180f;
    private const float Millimeter = 1e-3f;

    // Tracked: ring top at 0.95 m, boom pin 0.75 m ahead of and 1.05 m above it.
    private static readonly Vector2 BoomPin = new(0.75f, 0.95f + 1.05f);
    private static readonly float Reach = 5.2f + 2.6f + 1.35f; // boom + stick + bucket tip radius

    private static ExcavatorTransforms Solve(JointAngles angles, VehiclePose pose = default, Undercarriage? undercarriage = null) =>
        ExcavatorKinematics.Solve(ExcavatorDefinitionTests.Default(undercarriage), pose, angles);

    [TestMethod]
    public void AllZero_ArmPointsStraightAhead()
    {
        var transforms = Solve(default);

        JointTests.AssertVector(new Vector3(BoomPin.X + Reach, BoomPin.Y, 0), transforms.ToolTip, Millimeter);
        JointTests.AssertVector(new Vector3(9.9f, 2f, 0), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void BoomRaised90_ArmPointsStraightUp()
    {
        var transforms = Solve(new JointAngles(0, 90 * Degrees, 0, 0));

        JointTests.AssertVector(new Vector3(BoomPin.X, BoomPin.Y + Reach, 0), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void Swing180_ArmPointsBackward()
    {
        var transforms = Solve(new JointAngles(180 * Degrees, 0, 0, 0));

        JointTests.AssertVector(new Vector3(-(BoomPin.X + Reach), BoomPin.Y, 0), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void Swing90_TurnsLeft()
    {
        var transforms = Solve(new JointAngles(90 * Degrees, 0, 0, 0));

        JointTests.AssertVector(new Vector3(0, BoomPin.Y, -(BoomPin.X + Reach)), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void BentArm_MatchesThePlanarChain()
    {
        var angles = new JointAngles(0, 30 * Degrees, -100 * Degrees, -60 * Degrees);

        var transforms = Solve(angles);

        // Planar chain: each segment's absolute angle is the sum of the joint angles up to it.
        var boomAngle = angles.Boom;
        var stickAngle = boomAngle + angles.Stick;
        var toolAngle = stickAngle + angles.Tool;
        var expected = BoomPin + (5.2f * Direction(boomAngle)) + (2.6f * Direction(stickAngle)) + (1.35f * Direction(toolAngle));
        JointTests.AssertVector(new Vector3(expected, 0), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void VehiclePose_MovesAndTurnsEverything()
    {
        var pose = new VehiclePose(new Vector3(10, 0, -4), 90 * Degrees);

        var transforms = Solve(default, pose);

        // Heading 90° turns +X to −Z.
        JointTests.AssertVector(new Vector3(10, BoomPin.Y, -4 - (BoomPin.X + Reach)), transforms.ToolTip, Millimeter);
        JointTests.AssertVector(new Vector3(10, 0, -4), Vector3.Transform(Vector3.Zero, transforms[ComponentKind.Undercarriage]));
        JointTests.AssertVector(new Vector3(10, 0.95f, -4), Vector3.Transform(Vector3.Zero, transforms[ComponentKind.UpperStructure]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => transforms[(ComponentKind)9]);
    }

    [TestMethod]
    public void MountPoints_ChainFromRingToCoupler()
    {
        var transforms = Solve(default);

        JointTests.AssertVector(new Vector3(0, 0.95f, 0), Origin(transforms, ComponentKind.UpperStructure));
        JointTests.AssertVector(new Vector3(BoomPin, 0), Origin(transforms, ComponentKind.Boom));
        JointTests.AssertVector(new Vector3(BoomPin.X + 5.2f, BoomPin.Y, 0), Origin(transforms, ComponentKind.Stick));
        JointTests.AssertVector(new Vector3(BoomPin.X + 7.8f, BoomPin.Y, 0), Origin(transforms, ComponentKind.Tool));
    }

    [TestMethod]
    public void Wheeled_SitsHigherOnItsSlewingRing()
    {
        var transforms = Solve(default, undercarriage: BuiltInParts.Wheeled);

        JointTests.AssertVector(new Vector3(BoomPin.X + Reach, 1.3f + 1.05f, 0), transforms.ToolTip, Millimeter);
    }

    [TestMethod]
    public void Solve_RejectsNullDefinition()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorKinematics.Solve(null!, default, default));
    }

    [TestMethod]
    public void CylinderPose_PinsFollowTheirFrames()
    {
        var transforms = Solve(default);

        var boomRight = transforms.Cylinders[1];

        JointTests.AssertVector(new Vector3(1.0f, 0.95f + 0.05f, 0.36f), boomRight.Base);
        JointTests.AssertVector(new Vector3(BoomPin.X + 2.9f, BoomPin.Y + 0.25f, 0.36f), boomRight.Rod);
        Assert.AreEqual(Vector3.Distance(boomRight.Base, boomRight.Rod), boomRight.Length);
        Assert.AreEqual("boom-right", boomRight.Mount.Name);
    }

    [TestMethod]
    public void Cylinders_StayWithinTheirStrokeOverTheFullJointRange()
    {
        const int Steps = 90;
        var definition = ExcavatorDefinitionTests.Default();
        foreach (var cylinder in definition.Cylinders)
        {
            var joint = definition.GetJoint(cylinder.Joint);
            for (var i = 0; i <= Steps; i++)
            {
                var angle = joint.MinAngle + ((joint.MaxAngle - joint.MinAngle) * i / Steps);
                var angles = definition.DefaultJointAngles.With(cylinder.Joint, angle);
                var length = ExcavatorKinematics.Solve(definition, default, angles).Cylinders.Single(c => c.Mount.Name == cylinder.Name).Length;

                Assert.IsTrue(
                    length >= cylinder.Spec.RetractedLength && length <= cylinder.Spec.ExtendedLength,
                    $"{cylinder.Name} at {angle / Degrees:0.#}°: {length:0.###} m outside [{cylinder.Spec.RetractedLength}, {cylinder.Spec.ExtendedLength}].");
            }
        }
    }

    [TestMethod]
    public void Cylinders_UseMostOfTheirStroke()
    {
        var definition = ExcavatorDefinitionTests.Default();
        foreach (var cylinder in definition.Cylinders)
        {
            var joint = definition.GetJoint(cylinder.Joint);
            var atMin = Length(definition, cylinder, joint.MinAngle);
            var atMax = Length(definition, cylinder, joint.MaxAngle);

            Assert.IsGreaterThan(0.9f * cylinder.Spec.Stroke, MathF.Abs(atMax - atMin), $"{cylinder.Name} hardly moves over its joint's range.");
        }
    }

    private static float Length(ExcavatorDefinition definition, CylinderMount cylinder, float angle) =>
        ExcavatorKinematics.Solve(definition, default, definition.DefaultJointAngles.With(cylinder.Joint, angle)).Cylinders.Single(c => c.Mount == cylinder).Length;

    private static Vector2 Direction(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    private static Vector3 Origin(ExcavatorTransforms transforms, ComponentKind kind) => Vector3.Transform(Vector3.Zero, transforms[kind]);
}

[TestClass]
public sealed class ExcavatorTests
{
    [TestMethod]
    public void NewExcavator_HasDefaultJointAnglesAtThePose()
    {
        var pose = new VehiclePose(new Vector3(1, 0, 2), 0.5f);

        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), pose);

        Assert.AreEqual(excavator.Definition.DefaultJointAngles, excavator.Joints);
        Assert.AreEqual(pose, excavator.Pose);
        Assert.AreEqual(ExcavatorKinematics.Solve(excavator.Definition, pose, excavator.Joints).ToolTip, excavator.ToolTip);
    }

    [TestMethod]
    public void SetJoint_ClampsToTheJointLimits()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);

        excavator.SetJoint(JointKind.Boom, 10f);
        excavator.SetJoint(JointKind.Tool, -10f);
        excavator.SetJoint(JointKind.Swing, 3 * MathF.PI);

        Assert.AreEqual(excavator.Definition.GetJoint(JointKind.Boom).MaxAngle, excavator.Joints.Boom);
        Assert.AreEqual(excavator.Definition.GetJoint(JointKind.Tool).MinAngle, excavator.Joints.Tool);
        Assert.AreEqual(MathF.PI, excavator.Joints.Swing, 1e-4f);
    }

    [TestMethod]
    public void Transforms_FollowJointAndPoseChanges()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);
        var before = excavator.ToolTip;

        excavator.SetJoint(JointKind.Boom, 0.5f);
        var raised = excavator.ToolTip;
        excavator.Pose = new VehiclePose(new Vector3(0, 0, 5), 0);

        Assert.IsGreaterThan(before.Y, raised.Y);
        Assert.AreEqual(raised.Z + 5, excavator.ToolTip.Z, 1e-4f);
        var solution = excavator.Transforms;
        var again = excavator.Transforms;
        Assert.AreSame(solution, again, "Unchanged state reuses the solution.");
    }

    [TestMethod]
    public void ChangeTool_SwapsTheToolAndKeepsPoseAndJoints()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), new VehiclePose(Vector3.One, 1));
        excavator.SetJoint(JointKind.Stick, -1.5f);
        var joints = excavator.Joints;
        var tipBefore = excavator.ToolTip;

        excavator.ChangeTool(BuiltInParts.DitchBucket);

        Assert.AreSame(BuiltInParts.DitchBucket, excavator.Definition.Tool);
        Assert.AreEqual(joints, excavator.Joints);
        Assert.AreEqual(new VehiclePose(Vector3.One, 1), excavator.Pose);
        Assert.AreNotEqual(tipBefore, excavator.ToolTip, "The tool tip moves with the shorter ditch bucket.");
    }

    [TestMethod]
    public void ChangeTool_ThatDoesNotFit_ThrowsAndKeepsTheTool()
    {
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);

        Assert.ThrowsExactly<ArgumentException>(() => excavator.ChangeTool(ExcavatorDefinitionTests.MiniBucket));
        Assert.ThrowsExactly<ArgumentNullException>(() => excavator.ChangeTool(null!));

        Assert.AreSame(BuiltInParts.Bucket, excavator.Definition.Tool);
    }

    [TestMethod]
    public void Constructor_RejectsNullDefinition()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new Excavator(null!, default));
    }
}
