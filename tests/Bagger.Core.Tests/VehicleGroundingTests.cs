using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Soil;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class VehicleGroundingTests
{
    private const float Dt = 1f / 60;
    private const float Grade = 0.2f;

    // Rises along +X everywhere (also at the far edge, well above the floor).
    private static readonly HeightfieldSoil Ramp = new(surface: static (x, _) => Grade * (x + 10));

    private static readonly BoundingBox Footprint = BuiltInParts.Tracked.Bounds;

    [TestMethod]
    public void Fit_FacingUpTheSlope_PitchesTheFrontUp()
    {
        var pose = VehicleGrounding.Fit(new VehiclePose(new Vector3(5, 0, 2), 0), Footprint, Ramp);

        Assert.AreEqual(MathF.Atan(Grade), pose.Pitch, 1e-5f);
        Assert.AreEqual(0f, pose.Roll, 1e-6f);
        Assert.AreEqual(Grade * 15, pose.Position.Y, 1e-4f);
        Assert.AreEqual(new Vector3(5, pose.Position.Y, 2), pose.Position, "X and Z stay.");
        Assert.AreEqual(0f, pose.Heading);
    }

    [TestMethod]
    public void Fit_FacingDownTheSlope_PitchesTheFrontDown()
    {
        var pose = VehicleGrounding.Fit(new VehiclePose(new Vector3(5, 0, 2), MathF.PI), Footprint, Ramp);

        Assert.AreEqual(-MathF.Atan(Grade), pose.Pitch, 1e-5f);
        Assert.AreEqual(0f, pose.Roll, 1e-5f);
    }

    [TestMethod]
    public void Fit_AcrossTheSlope_RollsTowardTheLowSide()
    {
        // Heading +90° faces −Z, so the right side (+Z in the vehicle frame) points to +X: uphill.
        var right = VehicleGrounding.Fit(new VehiclePose(new Vector3(5, 0, 2), MathF.PI / 2), Footprint, Ramp);
        var left = VehicleGrounding.Fit(new VehiclePose(new Vector3(5, 0, 2), -MathF.PI / 2), Footprint, Ramp);

        Assert.AreEqual(-MathF.Atan(Grade), right.Roll, 1e-5f, "The right side is higher.");
        Assert.AreEqual(MathF.Atan(Grade), left.Roll, 1e-5f, "The right side is lower.");
        Assert.AreEqual(0f, right.Pitch, 1e-5f);
        Assert.AreEqual(Grade * 15, right.Position.Y, 1e-4f);
    }

    [TestMethod]
    public void Fit_WithAnOffCenterFootprint_KeepsTheOriginOnThePlane()
    {
        var footprint = new BoundingBox(new Vector3(-1, 0, -0.5f), new Vector3(3, 1, 2.5f));

        var pose = VehicleGrounding.Fit(new VehiclePose(new Vector3(5, 0, 2), 0.3f), footprint, Ramp);

        Assert.AreEqual(Grade * 15, pose.Position.Y, 1e-4f);
    }

    [TestMethod]
    public void Fit_OnFlatGround_IsLevelAtTheSurface()
    {
        var pose = VehicleGrounding.Fit(new VehiclePose(new Vector3(1, 7, 1), 1), Footprint, new HeightfieldSoil());

        Assert.AreEqual(new VehiclePose(new Vector3(1, 0, 1), 1), pose);
        Assert.IsTrue(float.IsPositive(pose.Roll) && float.IsPositive(pose.Pitch), "No negative zeros in the snapshot.");
        Assert.ThrowsExactly<ArgumentNullException>(() => VehicleGrounding.Fit(pose, Footprint, null!));
    }

    [TestMethod]
    public void Follow_EasesTowardTheGroundAndSettlesOnIt()
    {
        var start = new VehiclePose(new Vector3(5, 0, 2), 0);
        var target = VehicleGrounding.Fit(start, Footprint, Ramp);

        var first = VehicleGrounding.Follow(start, Footprint, Ramp, Dt);
        var pose = first;
        for (var i = 0; i < 120; i++)
        {
            pose = VehicleGrounding.Follow(pose, Footprint, Ramp, Dt);
        }

        var follow = 1 - MathF.Exp(-Dt / VehicleGrounding.SettleTime);
        Assert.AreEqual(target.Position.Y * follow, first.Position.Y, 1e-4f);
        Assert.AreEqual(target.Pitch * follow, first.Pitch, 1e-5f);
        Assert.AreEqual(target.Position.Y, pose.Position.Y, 1e-4f);
        Assert.AreEqual(target.Pitch, pose.Pitch, 1e-5f);
        Assert.AreEqual(target.Roll, pose.Roll, 1e-5f);
        Assert.AreEqual(start.Position.X, pose.Position.X);
    }

    [TestMethod]
    public void Transform_PitchRaisesTheFrontAndRollLowersTheRight()
    {
        var pitched = new VehiclePose(Vector3.Zero, 0) { Pitch = 0.3f }.Transform;
        var rolled = new VehiclePose(Vector3.Zero, 0) { Roll = 0.3f }.Transform;
        var turned = new VehiclePose(new Vector3(1, 2, 3), MathF.PI / 2) { Pitch = 0.3f }.Transform;

        Assert.IsGreaterThan(0f, Vector3.Transform(Vector3.UnitX, pitched).Y);
        Assert.IsLessThan(0f, Vector3.Transform(Vector3.UnitZ, rolled).Y);
        var nose = Vector3.Transform(Vector3.UnitX, turned) - new Vector3(1, 2, 3);
        Assert.AreEqual(MathF.Sin(0.3f), nose.Y, 1e-5f, "Pitch is about the vehicle's own sideways axis.");
        Assert.AreEqual(-MathF.Cos(0.3f), nose.Z, 1e-5f, "Facing −Z after the heading.");
    }

    [TestMethod]
    public void Excavator_DrivingWithGround_FollowsTheSurface()
    {
        var excavator = new Excavator(PartsCatalog.Default.Build(PartsCatalog.Default.DefaultSelection), new VehiclePose(new Vector3(-5, 0, 0), 0));
        excavator.SettleOn(Ramp);
        Assert.AreEqual(Grade * 5, excavator.Pose.Position.Y, 1e-4f);

        for (var i = 0; i < 60; i++)
        {
            excavator.Update(new ControlInput(1, 0, 0, 0, 0, 0), Dt, new PlayArea(64), Ramp);
        }

        var pose = excavator.Pose;
        Assert.IsGreaterThan(-5f, pose.Position.X);
        Assert.AreEqual(Ramp.SurfaceHeight(pose.Position.X, 0), pose.Position.Y, 0.06f, "Slightly behind while climbing.");
        Assert.AreEqual(MathF.Atan(Grade), pose.Pitch, 1e-4f);
        Assert.AreEqual(excavator.Transforms[ComponentKind.Undercarriage], pose.Transform);
    }

    [TestMethod]
    public void Excavator_WithoutGround_KeepsItsHeightAndTilt()
    {
        var excavator = new Excavator(PartsCatalog.Default.Build(PartsCatalog.Default.DefaultSelection), new VehiclePose(new Vector3(0, 1, 0), 0) { Pitch = 0.1f });

        excavator.Update(new ControlInput(1, 0, 0, 0, 0, 0), Dt, new PlayArea(64));

        Assert.AreEqual(1f, excavator.Pose.Position.Y);
        Assert.AreEqual(0.1f, excavator.Pose.Pitch);
    }

    [TestMethod]
    public void Scene_OnTheSlopeTerrain_PitchesUpAfterDrivingOntoTheRamp()
    {
        var scene = new GameScene(soil: TestTerrains.Create(TestTerrain.TestSlope));

        for (var i = 0; i < 300; i++)
        {
            scene.Update(new GameTime(i, Dt), new ControlInput(1, 0, 0, 0, 0, 0));
        }

        var snapshot = scene.Snapshot();
        Assert.IsGreaterThan(TestTerrains.SlopeStart + 2, snapshot.Position.X, "Fully on the ramp.");
        Assert.AreEqual(MathF.Atan(TestTerrains.SlopeGrade), snapshot.Pitch, 1e-3f);
        Assert.AreEqual(0f, snapshot.Roll, 1e-5f);
        Assert.IsGreaterThan(0f, snapshot.Position.Y);
    }
}
