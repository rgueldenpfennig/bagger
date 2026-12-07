using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ExcavatorCameraTests
{
    private const float Dt = 1f / 60;
    private const float Deg = MathF.PI / 180;

    private static Excavator Spawn(VehiclePose pose = default) => new(PartsCatalog.Default.Build(PartsCatalog.Default.DefaultSelection), pose);

    private static Vector3 Ndc(Camera camera, Vector3 point, float aspect)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), camera.ViewMatrix * camera.GetProjectionMatrix(aspect));
        Assert.IsGreaterThan(0f, clip.W, $"{point} is behind the camera.");
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    private static void AssertOnScreen(Camera camera, Vector3 point, float aspect, string what)
    {
        var ndc = Ndc(camera, point, aspect);
        Assert.IsTrue(MathF.Abs(ndc.X) <= 1 && MathF.Abs(ndc.Y) <= 1, $"{what} at {point} is off screen: {ndc}.");
    }

    private static float Bearing(Vector3 from, Vector3 to) => MathF.Atan2(-(to.Z - from.Z), to.X - from.X);

    [TestMethod]
    public void New_IsAChaseCameraBehindAndAboveTheHouse()
    {
        var excavator = Spawn();

        var rig = new ExcavatorCamera(excavator);

        Assert.AreEqual(CameraMode.Chase, rig.Mode);
        var focus = Vector3.Transform(new Vector3(0, ExcavatorCamera.FocusHeight, 0), excavator.Transforms[ComponentKind.UpperStructure]);
        Assert.AreEqual(focus + new Vector3(-ExcavatorCamera.ChaseDistance, ExcavatorCamera.ChaseHeight, -ExcavatorCamera.ChaseSide), rig.Camera.Position, "Behind, above and toward the cab (−Z).");
        Assert.IsGreaterThan(rig.Camera.Target.Y, rig.Camera.Position.Y, "Looks down.");
        Assert.IsGreaterThan(0f, rig.Camera.Target.X, "Looks ahead, toward the tool.");
    }

    [TestMethod]
    public void Chase_KeepsTheHouseAndTheToolInViewAcrossTheJointRanges()
    {
        var excavator = Spawn(new VehiclePose(new Vector3(3, 0, -4), 30 * Deg));
        var definition = excavator.Definition;
        float[] Range(JointKind kind) => [definition.GetJoint(kind).MinAngle, definition.GetJoint(kind).DefaultAngle, definition.GetJoint(kind).MaxAngle];

        foreach (var swing in new[] { 0f, 90 * Deg, 180 * Deg })
        {
            foreach (var boom in Range(JointKind.Boom))
            {
                foreach (var stick in Range(JointKind.Stick))
                {
                    foreach (var tool in Range(JointKind.Tool))
                    {
                        excavator.Joints = new JointAngles(swing, boom, stick, tool);
                        var camera = new ExcavatorCamera(excavator).Camera;
                        var pose = $"swing {swing / Deg:0}°, boom {boom / Deg:0}°, stick {stick / Deg:0}°, tool {tool / Deg:0}°";
                        foreach (var aspect in new[] { 16f / 9, 4f / 3 })
                        {
                            AssertOnScreen(camera, excavator.ToolTip, aspect, $"Tool tip ({pose})");
                            AssertOnScreen(camera, excavator.Transforms[ComponentKind.Tool].Translation, aspect, $"Coupler ({pose})");
                            AssertOnScreen(camera, excavator.Transforms[ComponentKind.UpperStructure].Translation, aspect, $"House ({pose})");
                            AssertOnScreen(camera, Vector3.Transform(new Vector3(-BuiltInParts.House.TailRadius, 0, 0), excavator.Transforms[ComponentKind.UpperStructure]), aspect, $"Counterweight ({pose})");
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    public void Chase_FollowsThePositionSmoothly()
    {
        var excavator = Spawn();
        var rig = new ExcavatorCamera(excavator);
        var before = rig.Camera.Position;
        excavator.Pose = new VehiclePose(new Vector3(5, 0, 0), 0);
        var rest = new ExcavatorCamera(excavator).Camera;

        rig.Update(excavator, Dt);

        var moved = rig.Camera.Position.X - before.X;
        Assert.IsTrue(moved is > 0 and < 1, $"One step closes only part of the gap ({moved} m).");
        for (var i = 0; i < 180; i++)
        {
            rig.Update(excavator, Dt);
        }

        Assert.AreEqual(0f, Vector3.Distance(rest.Position, rig.Camera.Position), 1e-3f);
        Assert.AreEqual(0f, Vector3.Distance(rest.Target, rig.Camera.Target), 1e-3f);
    }

    [TestMethod]
    public void Chase_FollowsTheSwingBehindTheHouse()
    {
        var excavator = Spawn();
        var rig = new ExcavatorCamera(excavator);

        excavator.SetJoint(JointKind.Swing, 90 * Deg);
        for (var i = 0; i < 240; i++)
        {
            rig.Update(excavator, Dt);
        }

        var focus = Vector3.Transform(new Vector3(0, ExcavatorCamera.FocusHeight, 0), excavator.Transforms[ComponentKind.UpperStructure]);
        // The house faces −Z now, so "behind" is +Z and the cab side is −X.
        Assert.AreEqual(ExcavatorCamera.ChaseDistance, rig.Camera.Position.Z - focus.Z, 1e-3f);
        Assert.AreEqual(-ExcavatorCamera.ChaseSide, rig.Camera.Position.X - focus.X, 1e-3f);
    }

    [TestMethod]
    public void Chase_TurnsTheShortWayAcrossTheWrap()
    {
        var excavator = Spawn(new VehiclePose(Vector3.Zero, 175 * Deg));
        var rig = new ExcavatorCamera(excavator);
        var focus = new Vector3(0, rig.Camera.Position.Y, 0);
        var start = Bearing(rig.Camera.Position with { Y = 0 }, focus with { Y = 0 });

        excavator.Pose = new VehiclePose(Vector3.Zero, -175 * Deg);
        rig.Update(excavator, Dt);

        var after = Bearing(rig.Camera.Position with { Y = 0 }, focus with { Y = 0 });
        Assert.IsLessThan(2 * Deg, MathF.Abs(JointDefinition.Wrap(after - start)));
    }

    [TestMethod]
    public void ToggleMode_SwitchesBetweenChaseAndCab()
    {
        var excavator = Spawn();
        var rig = new ExcavatorCamera(excavator);
        var chase = rig.Camera;

        rig.ToggleMode(excavator);
        Assert.AreEqual(CameraMode.Cab, rig.Mode);
        Assert.AreNotEqual(chase, rig.Camera);

        rig.ToggleMode(excavator);
        Assert.AreEqual(CameraMode.Chase, rig.Mode);
        Assert.AreEqual(chase, rig.Camera);
    }

    [TestMethod]
    public void Cab_SeesFromTheSeatAheadWithTheToolInView()
    {
        var excavator = Spawn();
        var rig = new ExcavatorCamera(excavator);
        var house = BuiltInParts.House;

        rig.ToggleMode(excavator);

        var eye = house.OperatorEye;
        Assert.IsTrue(eye.X > house.FrontLength - house.CabLength && eye.X < house.FrontLength, "Inside the cab, front to back.");
        Assert.IsTrue(eye.Z > -house.Width / 2 && eye.Z < (-house.Width / 2) + house.CabWidth, "Inside the cab, side to side.");
        Assert.IsTrue(eye.Y > house.DeckHeight + 0.45f && eye.Y < house.DeckHeight + house.CabHeight, "Behind the cab glass.");
        Assert.AreEqual(Vector3.Transform(eye, excavator.Transforms[ComponentKind.UpperStructure]), rig.Camera.Position);
        Assert.IsGreaterThan(rig.Camera.Position.X, rig.Camera.Target.X, "Looks ahead.");
        AssertOnScreen(rig.Camera, excavator.ToolTip, 16f / 9, "Tool tip");
    }

    [TestMethod]
    public void Cab_TurnsWithTheHouseWithoutLag()
    {
        var excavator = Spawn();
        var rig = new ExcavatorCamera(excavator);
        rig.ToggleMode(excavator);

        excavator.Update(new ControlInput(1, 0, 1, 0, 0, 0), Dt, GameScene.PlayArea);
        rig.Update(excavator, Dt);

        var house = excavator.Transforms[ComponentKind.UpperStructure];
        Assert.AreEqual(Vector3.Transform(BuiltInParts.House.OperatorEye, house), rig.Camera.Position);
        Assert.AreEqual(Vector3.Transform(BuiltInParts.House.OperatorEye + ExcavatorCamera.CabLookDirection, house), rig.Camera.Target);
    }
}
