using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ExcavatorMotionTests
{
    private const float Dt = 1f / 60;
    private const float Deg = MathF.PI / 180;
    private const float Eps = 1e-4f;
    private static readonly PlayArea Area = new(64);

    private static Excavator Spawn(Undercarriage undercarriage, VehiclePose pose = default) =>
        new(ExcavatorDefinition.Create(undercarriage, BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick, BuiltInParts.Bucket), pose);

    private static void Run(Excavator excavator, ControlInput input, float seconds)
    {
        var ticks = (int)MathF.Round(seconds / Dt);
        for (var i = 0; i < ticks; i++)
        {
            excavator.Update(input, Dt, Area);
        }
    }

    private static ControlInput Drive(float drive, float turn = 0) => new(drive, turn, 0, 0, 0, 0);

    private static ControlInput Joint(JointKind kind, float axis) => kind switch
    {
        JointKind.Swing => new(0, 0, axis, 0, 0, 0),
        JointKind.Boom => new(0, 0, 0, axis, 0, 0),
        JointKind.Stick => new(0, 0, 0, 0, axis, 0),
        _ => new(0, 0, 0, 0, 0, axis),
    };

    [TestMethod]
    public void BuiltInTuning_MatchesTheArcadeTargets()
    {
        Assert.AreEqual(new TrackDrive(3f, 2.5f, 4f, 45 * Deg, 120 * Deg), BuiltInParts.Tracked.Drive);
        Assert.AreEqual(new WheelDrive(8f, 3f, 4f, 35 * Deg, 70 * Deg), BuiltInParts.Wheeled.Drive);
        Assert.AreEqual(45 * Deg, BuiltInParts.Tracked.SlewingRing.Joint!.Motion.MaxSpeed);
        Assert.AreEqual(45 * Deg, BuiltInParts.Wheeled.SlewingRing.Joint!.Motion.MaxSpeed);
        foreach (var joint in new[] { BuiltInParts.House.BoomJoint, BuiltInParts.Boom.StickJoint, BuiltInParts.Stick.ToolJoint })
        {
            Assert.IsTrue(joint.Motion.MaxSpeed is >= 30 * Deg and <= 60 * Deg, $"{joint.Kind}: {joint.Motion.MaxSpeed / Deg}°/s");
            Assert.IsLessThanOrEqualTo(0.25f, joint.Motion.MaxSpeed / joint.Motion.Acceleration, $"{joint.Kind}: the ease-in is short.");
        }
    }

    [TestMethod]
    public void Tracked_SpinsOnTheSpot()
    {
        var excavator = Spawn(BuiltInParts.Tracked);

        Run(excavator, Drive(0, turn: 1), 1f);

        Assert.AreEqual(Vector3.Zero, excavator.Pose.Position);
        Assert.IsTrue(excavator.Pose.Heading is > 30 * Deg and < 45 * Deg, $"Heading {excavator.Pose.Heading / Deg}°");
        Assert.AreEqual(45 * Deg, excavator.Drive.YawRate, Eps);
        Assert.AreEqual(0f, excavator.Drive.Speed);
    }

    [TestMethod]
    public void Tracked_TurnsRightWithNegativeInput()
    {
        var excavator = Spawn(BuiltInParts.Tracked);

        Run(excavator, Drive(0, turn: -1), 0.5f);

        Assert.IsLessThan(0f, excavator.Pose.Heading);
    }

    [TestMethod]
    public void Tracked_AcceleratesSmoothlyToThreeMetersPerSecond()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var previous = 0f;

        for (var tick = 0; tick < 120; tick++)
        {
            excavator.Update(Drive(1), Dt, Area);
            Assert.IsLessThanOrEqualTo(2.5f * Dt + Eps, excavator.Drive.Speed - previous, $"Tick {tick} jumps.");
            previous = excavator.Drive.Speed;
            if (tick == 29)
            {
                Assert.AreEqual(1.25f, excavator.Drive.Speed, 0.01f, "2.5 m/s² for 0.5 s.");
            }
        }

        Assert.AreEqual(3f, excavator.Drive.Speed);
        Assert.AreEqual(3f, excavator.Velocity.X, Eps);
        Assert.IsGreaterThan(3f, excavator.Pose.Position.X);
    }

    [TestMethod]
    public void Wheeled_AcceleratesSmoothlyToEightMetersPerSecond()
    {
        var excavator = Spawn(BuiltInParts.Wheeled);

        Run(excavator, Drive(1), 1f);
        Assert.AreEqual(3f, excavator.Drive.Speed, 0.01f, "3 m/s² for 1 s.");

        Run(excavator, Drive(1), 2f);
        Assert.AreEqual(8f, excavator.Drive.Speed);
    }

    [TestMethod]
    public void Release_BrakesSmoothlyToAStandstill()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        Run(excavator, Drive(1), 2f);

        Run(excavator, ControlInput.None, 0.5f);
        Assert.AreEqual(1f, excavator.Drive.Speed, 0.01f, "4 m/s² for 0.5 s from 3 m/s.");

        Run(excavator, ControlInput.None, 1f);
        Assert.AreEqual(0f, excavator.Drive.Speed);
        var stopped = excavator.Pose;
        Run(excavator, ControlInput.None, 1f);
        Assert.AreEqual(stopped, excavator.Pose);
    }

    [TestMethod]
    public void Reversing_BrakesThroughZeroWithoutJumping()
    {
        var excavator = Spawn(BuiltInParts.Wheeled);
        Run(excavator, Drive(1), 1f);
        var previous = excavator.Drive.Speed;
        var sawZero = false;

        for (var tick = 0; tick < 300; tick++)
        {
            excavator.Update(Drive(-1), Dt, Area);
            Assert.IsLessThanOrEqualTo(4f * Dt + Eps, MathF.Abs(excavator.Drive.Speed - previous), $"Tick {tick} jumps.");
            sawZero |= excavator.Drive.Speed == 0;
            previous = excavator.Drive.Speed;
        }

        Assert.IsTrue(sawZero, "The machine stops before it reverses.");
        Assert.AreEqual(-8f, excavator.Drive.Speed);
    }

    [TestMethod]
    public void Wheeled_CannotTurnWhileStandingStill()
    {
        var excavator = Spawn(BuiltInParts.Wheeled);

        Run(excavator, Drive(0, turn: 1), 1f);

        Assert.AreEqual(new VehiclePose(Vector3.Zero, 0), excavator.Pose);
        Assert.AreEqual(35 * Deg, excavator.Drive.SteeringAngle, Eps, "The wheels still steer.");
        Assert.AreEqual(0f, excavator.Drive.YawRate);
    }

    [TestMethod]
    public void Wheeled_TurningRadiusMatchesWheelbaseAndSteeringAngle()
    {
        var excavator = Spawn(BuiltInParts.Wheeled);
        var steady = Drive(0.5f, turn: 1);
        Run(excavator, steady, 2f);
        Assert.AreEqual(4f, excavator.Drive.Speed);
        var radius = BuiltInParts.Wheeled.Wheelbase / MathF.Tan(35 * Deg);
        var start = excavator.Pose;
        var center = start.Position + (ExcavatorMotion.Forward(start.Heading + (90 * Deg)) * radius);

        for (var tick = 0; tick < 120; tick++)
        {
            excavator.Update(steady, Dt, Area);
            Assert.AreEqual(radius, Vector3.Distance(center, excavator.Pose.Position), 1e-3f, $"Tick {tick}");
        }

        Assert.AreEqual(4f / radius, excavator.Drive.YawRate, Eps);
    }

    [TestMethod]
    public void HalfAxis_GivesHalfTheTopSpeed()
    {
        var tracked = Spawn(BuiltInParts.Tracked);
        var wheeled = Spawn(BuiltInParts.Wheeled);
        var boom = Spawn(BuiltInParts.Tracked);

        Run(tracked, Drive(0.5f, turn: 0.5f), 3f);
        Run(wheeled, Drive(0.5f), 3f);
        Run(boom, Joint(JointKind.Boom, 0.5f), 0.5f);

        Assert.AreEqual(1.5f, tracked.Drive.Speed);
        Assert.AreEqual(22.5f * Deg, tracked.Drive.YawRate, Eps);
        Assert.AreEqual(4f, wheeled.Drive.Speed);
        Assert.AreEqual(20 * Deg, boom.JointSpeeds.Boom, Eps);
    }

    [TestMethod]
    public void AxisBeyondOne_IsClamped()
    {
        var excavator = Spawn(BuiltInParts.Tracked);

        Run(excavator, new ControlInput(5, -5, 5, 5, 5, 5), 2f);

        Assert.AreEqual(3f, excavator.Drive.Speed);
        Assert.AreEqual(-45 * Deg, excavator.Drive.YawRate, Eps);
        Assert.AreEqual(45 * Deg, excavator.JointSpeeds.Swing, Eps);
    }

    [TestMethod]
    [DataRow(JointKind.Swing, 45f)]
    [DataRow(JointKind.Boom, 40f)]
    [DataRow(JointKind.Stick, 45f)]
    [DataRow(JointKind.Tool, 60f)]
    public void Joint_EasesInToItsRate(JointKind kind, float degreesPerSecond)
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var joint = excavator.Definition.GetJoint(kind);
        var axis = kind == JointKind.Tool ? -1 : 1; // The tool's default sits near its dump limit.

        excavator.Update(Joint(kind, axis), Dt, Area);
        Assert.AreEqual(joint.Motion.Acceleration * Dt, MathF.Abs(excavator.JointSpeeds[kind]), Eps, "The first step only starts moving.");
        Assert.IsTrue(excavator.IsJointMoving);

        Run(excavator, Joint(kind, axis), 0.4f);
        Assert.AreEqual(axis * degreesPerSecond * Deg, excavator.JointSpeeds[kind], Eps);
    }

    [TestMethod]
    public void Joint_EasesOutWhenReleased()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        Run(excavator, Joint(JointKind.Boom, 1), 0.3f);

        excavator.Update(ControlInput.None, Dt, Area);
        Assert.IsGreaterThan(0f, excavator.JointSpeeds.Boom, "Still moving right after release.");

        Run(excavator, ControlInput.None, 0.3f);
        Assert.IsFalse(excavator.IsJointMoving);
    }

    [TestMethod]
    [DataRow(JointKind.Boom, 1)]
    [DataRow(JointKind.Boom, -1)]
    [DataRow(JointKind.Stick, 1)]
    [DataRow(JointKind.Stick, -1)]
    [DataRow(JointKind.Tool, 1)]
    [DataRow(JointKind.Tool, -1)]
    public void Joint_StopsExactlyAtItsLimit(JointKind kind, int axis)
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var joint = excavator.Definition.GetJoint(kind);
        var limit = axis > 0 ? joint.MaxAngle : joint.MinAngle;
        var previousSpeed = 0f;
        var slowedDown = false;

        for (var tick = 0; tick < 600; tick++)
        {
            excavator.Update(Joint(kind, axis), Dt, Area);
            var angle = excavator.Joints[kind];
            Assert.IsTrue(angle >= joint.MinAngle && angle <= joint.MaxAngle, $"Tick {tick}: {angle} outside the range.");
            slowedDown |= MathF.Abs(excavator.JointSpeeds[kind]) < MathF.Abs(previousSpeed) && angle != limit;
            previousSpeed = excavator.JointSpeeds[kind];
        }

        Assert.AreEqual(limit, excavator.Joints[kind]);
        Assert.AreEqual(0f, excavator.JointSpeeds[kind]);
        Assert.IsTrue(slowedDown, "The joint eases out before its limit.");
        Assert.IsFalse(excavator.IsJointMoving);
    }

    [TestMethod]
    public void Swing_IsUnlimitedAndWraps()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var turned = 0f;
        var previous = excavator.Joints.Swing;

        for (var tick = 0; tick < 600; tick++)
        {
            excavator.Update(Joint(JointKind.Swing, 1), Dt, Area);
            var swing = excavator.Joints.Swing;
            Assert.IsTrue(swing > -MathF.PI && swing <= MathF.PI, $"Swing {swing}");
            turned += JointDefinition.Wrap(swing - previous);
            previous = swing;
        }

        Assert.AreEqual(450 * Deg - (45 * Deg * (1f / 3) / 2), turned, 0.01f, "45°/s for 10 s, minus the ease-in.");
    }

    [TestMethod]
    public void JointsAndDrive_WorkAtTheSameTime()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var start = excavator.Joints;

        Run(excavator, new ControlInput(1, 1, 1, 1, 1, -1), 0.5f);

        Assert.AreNotEqual(Vector3.Zero, excavator.Pose.Position);
        Assert.AreNotEqual(0f, excavator.Pose.Heading);
        Assert.IsGreaterThan(start.Swing, excavator.Joints.Swing);
        Assert.IsGreaterThan(start.Boom, excavator.Joints.Boom);
        Assert.IsGreaterThan(start.Stick, excavator.Joints.Stick);
        Assert.IsLessThan(start.Tool, excavator.Joints.Tool);
    }

    [TestMethod]
    public void Edge_StopsTheMachineWithItsTracksOnThePlane()
    {
        var excavator = Spawn(BuiltInParts.Tracked, new VehiclePose(new Vector3(26, 0, 3), 0));

        Run(excavator, Drive(1), 5f);

        Assert.AreEqual(32 - (BuiltInParts.Tracked.Length / 2), excavator.Pose.Position.X);
        Assert.AreEqual(3f, excavator.Pose.Position.Z);
        Assert.AreEqual(0f, excavator.Drive.Speed);
    }

    [TestMethod]
    public void Edge_StopsAWheeledMachineDrivingDiagonallyIntoTheCorner()
    {
        var excavator = Spawn(BuiltInParts.Wheeled, new VehiclePose(new Vector3(-20, 0, -20), 135 * Deg));

        Run(excavator, Drive(1), 10f);

        var bounds = BuiltInParts.Wheeled.Bounds;
        var reach = (bounds.Max.X + bounds.Max.Z) * MathF.Sqrt(0.5f);
        Assert.AreEqual(-32 + reach, excavator.Pose.Position.X, Eps);
        Assert.AreEqual(-32 + reach, excavator.Pose.Position.Z, Eps);
        Assert.AreEqual(new DriveState(0, 0, 0), excavator.Drive);
    }

    [TestMethod]
    public void Edge_StillLetsTracksSpin()
    {
        var excavator = Spawn(BuiltInParts.Tracked, new VehiclePose(new Vector3(30.05f, 0, 0), 0));

        Run(excavator, Drive(1, turn: 1), 1f);

        Assert.AreEqual(0f, excavator.Drive.Speed);
        Assert.AreEqual(45 * Deg, excavator.Drive.YawRate, Eps);
        Assert.IsGreaterThan(0f, excavator.Pose.Heading);
    }

    [TestMethod]
    public void Update_WithoutChange_KeepsTheTransforms()
    {
        var excavator = Spawn(BuiltInParts.Tracked);
        var transforms = excavator.Transforms;

        excavator.Update(ControlInput.None, Dt, Area);

        Assert.AreSame(transforms, excavator.Transforms);
        excavator.Update(Drive(1), Dt, Area);
        Assert.AreNotSame(transforms, excavator.Transforms);
    }

    [TestMethod]
    public void Approach_MovesTowardTheTargetWithoutOvershoot()
    {
        Assert.AreEqual(1f, ExcavatorMotion.Approach(0, 5, 1));
        Assert.AreEqual(-1f, ExcavatorMotion.Approach(0, -5, 1));
        Assert.AreEqual(0.5f, ExcavatorMotion.Approach(0, 0.5f, 1));
        Assert.AreEqual(-0.5f, ExcavatorMotion.Approach(0, -0.5f, 1));
    }

    [TestMethod]
    public void Advance_FollowsTheHeading()
    {
        var pose = ExcavatorMotion.Advance(new VehiclePose(Vector3.Zero, 90 * Deg), new DriveState(2, 0, 0), 0.5f);

        Assert.AreEqual(0f, pose.Position.X, Eps);
        Assert.AreEqual(-1f, pose.Position.Z, Eps, "Heading 90° (turned left) faces −Z.");
    }

    [TestMethod]
    public void StepDrive_RejectsUnknownUndercarriages()
    {
        Assert.ThrowsExactly<ArgumentException>(() => ExcavatorMotion.StepDrive(new HoverUndercarriage { TravelSound = BuiltInParts.Tracked.TravelSound }, default, 1, 0, Dt));
    }

    [TestMethod]
    public void StepJoint_WithoutMotion_DoesNotMove()
    {
        var joint = JointDefinition.Limited(JointKind.Boom, Vector3.UnitZ, -1, 1, 0);

        Assert.AreEqual((0f, 0f), ExcavatorMotion.StepJoint(joint, 0, 0, 1, Dt));
    }

    private sealed record HoverUndercarriage() : Undercarriage("hover", "part.hover", 1f, default)
    {
        public override BoundingBox Bounds => new(-Vector3.One, Vector3.One);
    }
}
