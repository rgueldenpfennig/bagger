using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

/// <summary>The joint-crossing hydraulic hoses: layout, routing over the joints' ranges, and how they are drawn.</summary>
[TestClass]
public sealed class HoseTests
{
    private const float Millimeter = 1e-3f;

    public static IEnumerable<object[]> Assemblies =>
    [
        ["tracked", "bucket"],
        ["wheeled", "ditch-bucket"],
    ];

    [TestMethod]
    public void Layout_HasTwoHosesPerCylinderFromItsBaseComponent()
    {
        var definition = Definition("tracked", "bucket");

        var hoses = HoseRouting.Layout(definition);

        Assert.HasCount(2 * definition.Cylinders.Count, hoses);
        for (var i = 0; i < definition.Cylinders.Count; i++)
        {
            var cylinder = definition.Cylinders[i];
            var own = hoses.Where(h => h.Cylinder == i).ToArray();
            CollectionAssert.AreEqual(new[] { $"{cylinder.Name}-cap", $"{cylinder.Name}-rod" }, own.Select(h => h.Name).ToArray());
            foreach (var hose in own)
            {
                Assert.IsTrue(definition[cylinder.BaseFrame].Bounds.Contains(hose.Port, 1e-4f), $"{hose.Name}: the fixed port is on its component.");
                Assert.AreEqual(cylinder.Spec.BarrelRadius, new Vector2(hose.BarrelPort.X, hose.BarrelPort.Z).Length(), 1e-4f, $"{hose.Name}: the fitting sits on the barrel's surface.");
                Assert.IsTrue(hose.BarrelPort.Y > 0 && hose.BarrelPort.Y < ExcavatorMeshes.BarrelLength(cylinder.Spec), $"{hose.Name}: along the barrel.");
                Assert.AreEqual(1f, hose.PortExit.Length(), 1e-5f);
                Assert.AreEqual(1f, hose.BarrelExit.Length(), 1e-5f);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Assemblies))]
    public void Route_EndsStayOnTheirPortsInEverySampledPose(string undercarriage, string tool)
    {
        var definition = Definition(undercarriage, tool);
        var hoses = HoseRouting.Layout(definition);
        Span<Vector3> waypoints = stackalloc Vector3[HoseRouting.Waypoints];
        var pose = new VehiclePose(new Vector3(4, 0.3f, -6), 2.2f) { Pitch = 0.12f, Roll = -0.08f };

        foreach (var angles in SampledAngles(definition, swing: 1.1f))
        {
            var transforms = ExcavatorKinematics.Solve(definition, pose, angles);
            foreach (var hose in hoses)
            {
                HoseRouting.Route(definition, transforms, hose, waypoints);

                var cylinder = transforms.Cylinders[hose.Cylinder];
                var port = Vector3.Transform(hose.Port, transforms[definition.Cylinders[hose.Cylinder].BaseFrame]);
                var barrelPort = BarrelPoint(cylinder, transforms[ComponentKind.UpperStructure], hose.BarrelPort);
                Assert.IsLessThan(Millimeter, Vector3.Distance(port, waypoints[0]), $"{hose.Name} at {angles}: fixed port.");
                Assert.IsLessThan(Millimeter, Vector3.Distance(barrelPort, waypoints[HoseRouting.Waypoints - 1]), $"{hose.Name} at {angles}: barrel port.");
                Assert.IsLessThan(Millimeter, Vector3.Distance(port, HoseRouting.PortPosition(definition, transforms, hose)));
                Assert.IsLessThan(Millimeter, Vector3.Distance(barrelPort, HoseRouting.BarrelPortPosition(transforms, hose)));
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Assemblies))]
    public void Route_NeitherKinksNorOverstretchesAtAnyJointLimit(string undercarriage, string tool)
    {
        var definition = Definition(undercarriage, tool);
        var hoses = HoseRouting.Layout(definition);
        Span<Vector3> waypoints = stackalloc Vector3[HoseRouting.Waypoints];
        var rest = new float[hoses.Count];
        var atDefault = ExcavatorKinematics.Solve(definition, default, definition.DefaultJointAngles);
        for (var h = 0; h < hoses.Count; h++)
        {
            HoseRouting.Route(definition, atDefault, hoses[h], waypoints);
            rest[h] = HoseRouting.Length(waypoints);
        }

        foreach (var angles in SampledAngles(definition, swing: 0))
        {
            var transforms = ExcavatorKinematics.Solve(definition, default, angles);
            for (var h = 0; h < hoses.Count; h++)
            {
                HoseRouting.Route(definition, transforms, hoses[h], waypoints);

                var stretch = HoseRouting.Length(waypoints) / rest[h];
                Assert.IsTrue(stretch is >= HoseRouting.MinStretch and <= HoseRouting.MaxStretch, $"{hoses[h].Name} at {angles}: {stretch:F3} × its rest length.");
                Assert.IsLessThanOrEqualTo(HoseRouting.MaxBend, HoseRouting.LargestBend(waypoints), $"{hoses[h].Name} at {angles}: kinked.");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Assemblies))]
    public void Route_WaypointsStayAroundTheTwoComponentsTheCylinderConnects(string undercarriage, string tool)
    {
        var definition = Definition(undercarriage, tool);
        var hoses = HoseRouting.Layout(definition);
        Span<Vector3> waypoints = stackalloc Vector3[HoseRouting.Waypoints];

        foreach (var angles in SampledAngles(definition, swing: 0.7f))
        {
            var transforms = ExcavatorKinematics.Solve(definition, new VehiclePose(Vector3.Zero, -0.4f) { Pitch = 0.1f }, angles);
            foreach (var hose in hoses)
            {
                var cylinder = definition.Cylinders[hose.Cylinder];
                var around = definition[cylinder.BaseFrame].Bounds.Transform(transforms[cylinder.BaseFrame])
                    .Union(definition[cylinder.RodFrame].Bounds.Transform(transforms[cylinder.RodFrame]));

                HoseRouting.Route(definition, transforms, hose, waypoints);

                foreach (var point in waypoints)
                {
                    Assert.IsTrue(around.Contains(point, HoseRouting.ContainmentMargin), $"{hose.Name} at {angles}: {point} is outside {around}.");
                }
            }
        }
    }

    [TestMethod]
    public void Route_IsDeterministicAndSagsTowardTheBaseComponentsDown()
    {
        var definition = Definition("tracked", "bucket");
        var transforms = ExcavatorKinematics.Solve(definition, default, definition.DefaultJointAngles);
        var hose = HoseRouting.Layout(definition)[0];
        Span<Vector3> first = stackalloc Vector3[HoseRouting.Waypoints];
        Span<Vector3> second = stackalloc Vector3[HoseRouting.Waypoints];

        HoseRouting.Route(definition, transforms, hose, first);
        HoseRouting.Route(definition, transforms, hose, second);

        Assert.IsTrue(first.SequenceEqual(second));
        var start = first[0];
        var end = first[HoseRouting.Waypoints - 1];
        var handle = HoseRouting.HandleShare * Vector3.Distance(start, end);
        var startHandle = start + (Vector3.TransformNormal(hose.PortExit, transforms[ComponentKind.UpperStructure]) * handle);
        var endHandle = end + (Vector3.TransformNormal(hose.BarrelExit, HoseRouting.BarrelFrame(transforms.Cylinders[0], transforms[ComponentKind.UpperStructure])) * handle);
        var third = (8 * start / 27) + (4 * startHandle / 9) + (2 * endHandle / 9) + (end / 27);
        JointTests.AssertVector(third - new Vector3(0, HoseRouting.Sag, 0), first[1], 1e-4f, "On the curve, sagged along the house's −Y.");
    }

    [TestMethod]
    public void Route_RejectsTooFewWaypointsAndNullArguments()
    {
        var definition = Definition("tracked", "bucket");
        var transforms = ExcavatorKinematics.Solve(definition, default, definition.DefaultJointAngles);
        var hose = HoseRouting.Layout(definition)[0];

        Assert.ThrowsExactly<ArgumentException>(() => HoseRouting.Route(definition, transforms, hose, new Vector3[HoseRouting.Waypoints - 1]));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.Route(null!, transforms, hose, new Vector3[4]));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.Route(definition, null!, hose, new Vector3[4]));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.Route(definition, transforms, null!, new Vector3[4]));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.Layout(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.PortPosition(null!, transforms, hose));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.PortPosition(definition, null!, hose));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.PortPosition(definition, transforms, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.BarrelPortPosition(null!, hose));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.BarrelPortPosition(transforms, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.BoomPipeEnd(null!, 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => HoseRouting.StickValvePort(null!, 0));
    }

    [TestMethod]
    public void LengthAndBend_MeasureThePolyline()
    {
        ReadOnlySpan<Vector3> straight = [Vector3.Zero, Vector3.UnitX, 2 * Vector3.UnitX];
        ReadOnlySpan<Vector3> corner = [Vector3.Zero, Vector3.UnitX, Vector3.UnitX + Vector3.UnitY, Vector3.UnitY];

        Assert.AreEqual(2f, HoseRouting.Length(straight), 1e-6f);
        Assert.AreEqual(0f, HoseRouting.LargestBend(straight), 1e-3f);
        Assert.AreEqual(3f, HoseRouting.Length(corner), 1e-6f);
        Assert.AreEqual(MathF.PI / 2, HoseRouting.LargestBend(corner), 1e-5f);
    }

    [TestMethod]
    public void HosePiece_IsAnOpenSmoothTubeWithRadialNormals()
    {
        var mesh = ExcavatorMeshes.BuildHosePiece();

        Assert.AreEqual(2 * ExcavatorMeshes.HoseSegments, mesh.VertexCount, "One ring at each end, no caps.");
        Assert.AreEqual(2 * ExcavatorMeshes.HoseSegments, mesh.TriangleCount);
        var (min, max) = ExcavatorMeshesTests.Extent(mesh);
        Assert.AreEqual(0f, min.Y, 1e-6f);
        Assert.AreEqual(1f, max.Y, 1e-6f);
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            var position = mesh.GetPosition(i);
            Assert.AreEqual(HoseRouting.Radius, new Vector2(position.X, position.Z).Length(), 1e-5f);
            Assert.AreEqual(0f, mesh.GetNormal(i).Y, "No axial component: stretching along Y leaves the normal alone.");
            Assert.AreEqual(ExcavatorPalette.Hose.Linear, mesh.GetColor(i));
        }

        MeshAssert.HasUnitNormals(mesh);
    }

    [TestMethod]
    public void HosePieceMatrix_ScalesAlongTheAxisOnly_NormalsStayUnitAndPerpendicular()
    {
        var mesh = ExcavatorMeshes.BuildHosePiece();
        var house = Matrix4x4.CreateRotationY(0.8f) * Matrix4x4.CreateTranslation(3, 1, 2);
        (Vector3 From, Vector3 To)[] pieces =
        [
            (new Vector3(1, 2, 3), new Vector3(1.4f, 2.9f, 3.2f)),
            (new Vector3(0, 0, 0), new Vector3(0.02f, -0.05f, 0.01f)),
            (new Vector3(-1, 0.5f, 0), new Vector3(-1, 0.5f, 0) + (2.5f * Vector3.TransformNormal(Vector3.UnitZ, house))), // across the arm plane
        ];

        foreach (var (from, to) in pieces)
        {
            var model = ExcavatorRenderer.HosePiece(from, to, house);

            JointTests.AssertVector(from, Vector3.Transform(Vector3.Zero, model), 1e-5f);
            JointTests.AssertVector(to, Vector3.Transform(Vector3.UnitY, model), 1e-5f);
            var axis = Vector3.Normalize(to - from);
            for (var i = 0; i < mesh.VertexCount; i++)
            {
                // What the shader does: mat3(u_model) · normal.
                var normal = Vector3.TransformNormal(mesh.GetNormal(i), model);
                Assert.AreEqual(1f, normal.Length(), 1e-5f, "Unit length without renormalizing.");
                Assert.AreEqual(0f, Vector3.Dot(normal, axis), 1e-5f, "Perpendicular to the piece.");
                Assert.AreEqual(HoseRouting.Radius, DistanceToLine(Vector3.Transform(mesh.GetPosition(i), model), from, axis), 1e-5f, "The radius is not scaled.");
            }
        }
    }

    [TestMethod]
    public void JointOverlap_ClosesTheOuterSideOfTheBend()
    {
        Assert.AreEqual(0f, ExcavatorRenderer.JointOverlap(0), 1e-7f);
        Assert.AreEqual(HoseRouting.Radius, ExcavatorRenderer.JointOverlap(MathF.PI / 2), 1e-6f);
        Assert.AreEqual(ExcavatorRenderer.JointOverlap(HoseRouting.MaxBend), ExcavatorRenderer.JointOverlap(MathF.PI), "Clamped at the largest bend.");
    }

    [TestMethod]
    public void AddInstances_DrawsEveryHosePieceBetweenItsWaypoints()
    {
        var graphics = new FakeGraphicsDevice();
        var excavator = new Excavator(Definition("tracked", "bucket"), new VehiclePose(new Vector3(1, 0, 2), 0.5f));
        excavator.SetJoint(JointKind.Boom, 0.9f);
        excavator.SetJoint(JointKind.Tool, -2.2f);
        var batch = new InstanceBatch();

        new ExcavatorRenderer().AddInstances(graphics, batch, excavator);

        var hoses = HoseRouting.Layout(excavator.Definition);
        var first = 5 + 1 + (2 * excavator.Definition.Cylinders.Count);
        Assert.AreEqual(first + (hoses.Count * HoseRouting.Pieces), batch.Count);
        var pieceMesh = batch.MeshHandles[first];
        var waypoints = new Vector3[HoseRouting.Waypoints];
        for (var h = 0; h < hoses.Count; h++)
        {
            HoseRouting.Route(excavator.Definition, excavator.Transforms, hoses[h], waypoints);
            for (var k = 0; k < HoseRouting.Pieces; k++)
            {
                var index = first + (h * HoseRouting.Pieces) + k;
                Assert.AreEqual(pieceMesh, batch.MeshHandles[index], "All pieces share one mesh.");
                var model = batch.GetModelMatrix(index);
                var start = Vector3.Transform(Vector3.Zero, model);
                var end = Vector3.Transform(Vector3.UnitY, model);
                var axis = Vector3.Normalize(waypoints[k + 1] - waypoints[k]);
                Assert.AreEqual(0f, DistanceToLine(start, waypoints[k], axis), Millimeter, "On the segment's line.");
                Assert.AreEqual(0f, DistanceToLine(end, waypoints[k], axis), Millimeter);
                if (k == 0)
                {
                    JointTests.AssertVector(waypoints[0], start, Millimeter, "The hose starts at the fixed port.");
                }

                if (k == HoseRouting.Pieces - 1)
                {
                    JointTests.AssertVector(waypoints[HoseRouting.Waypoints - 1], end, Millimeter, "The hose ends at the barrel port.");
                }
            }
        }

        Assert.AreEqual(ExcavatorPalette.Hose.Linear, graphics.Meshes[pieceMesh].GetColor(0));
    }

    [TestMethod]
    public void BuildBarrel_WithHoses_AddsASteelFittingAtEachBarrelPort()
    {
        var definition = Definition("tracked", "bucket");
        var spec = definition.Cylinders[2].Spec;
        var hoses = HoseRouting.Layout(definition).Where(h => h.Cylinder == 2).ToArray();

        var plain = ExcavatorMeshes.BuildBarrel(spec);
        var fitted = ExcavatorMeshes.BuildBarrel(spec, hoses);

        Assert.AreEqual(plain.TriangleCount + (hoses.Length * FittingTriangles), fitted.TriangleCount);
        var steel = Enumerable.Range(0, fitted.VertexCount).Where(i => fitted.GetColor(i) == ExcavatorPalette.Steel.Linear).Select(fitted.GetPosition).ToArray();
        foreach (var hose in hoses)
        {
            Assert.IsTrue(steel.Any(p => Vector3.Distance(p, hose.BarrelPort + (hose.BarrelExit * ExcavatorMeshes.FittingLength)) <= ExcavatorMeshes.FittingRadius + 1e-4f), $"{hose.Name}: a fitting reaches out along the hose.");
        }

        MeshAssert.HasUnitNormals(fitted);
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.BuildBarrel(spec, null!));
    }

    [TestMethod]
    public void BoomAndStick_CarryTheFittingsTheirHosesStartFrom()
    {
        var definition = Definition("tracked", "bucket");
        var boom = ExcavatorMeshes.Build(definition.Boom);
        var stick = ExcavatorMeshes.Build(definition.Stick);

        foreach (var hose in HoseRouting.Layout(definition).Where(h => h.Cylinder >= 2))
        {
            var mesh = hose.Cylinder == 2 ? boom : stick;
            var tip = hose.Port + (hose.PortExit * ExcavatorMeshes.FittingLength);
            Assert.IsTrue(
                Enumerable.Range(0, mesh.VertexCount).Any(i => mesh.GetColor(i) == ExcavatorPalette.Steel.Linear && Vector3.Distance(mesh.GetPosition(i), tip) <= ExcavatorMeshes.FittingRadius + 1e-4f),
                $"{hose.Name}: a fitting at the fixed port.");
        }
    }

    // A capped 8-sided tube: 2 · 8 side triangles + 2 · (8 − 2) cap triangles.
    private const int FittingTriangles = (2 * ExcavatorMeshes.HoseSegments) + (2 * (ExcavatorMeshes.HoseSegments - 2));

    private static ExcavatorDefinition Definition(string undercarriage, string tool) =>
        PartsCatalog.Default.Build(new ExcavatorSelection(undercarriage, tool));

    // Every joint at its limits, its default and between: 5 × 5 × 5 configurations of boom, stick and tool.
    private static IEnumerable<JointAngles> SampledAngles(ExcavatorDefinition definition, float swing)
    {
        float[] Samples(JointKind kind)
        {
            var joint = definition.GetJoint(kind);
            return [joint.MinAngle, joint.DefaultAngle, (joint.MinAngle + joint.MaxAngle) / 2, joint.MinAngle + (0.8f * (joint.MaxAngle - joint.MinAngle)), joint.MaxAngle];
        }

        foreach (var boom in Samples(JointKind.Boom))
        {
            foreach (var stick in Samples(JointKind.Stick))
            {
                foreach (var tool in Samples(JointKind.Tool))
                {
                    yield return new JointAngles(swing, boom, stick, tool);
                }
            }
        }
    }

    // A point given in the barrel frame, built here from first principles: origin at the base pin, +Y toward the rod
    // pin, +Z the house's Z axis made perpendicular to it.
    private static Vector3 BarrelPoint(CylinderPose cylinder, Matrix4x4 house, Vector3 local)
    {
        var y = Vector3.Normalize(cylinder.Rod - cylinder.Base);
        var houseZ = Vector3.Normalize(new Vector3(house.M31, house.M32, house.M33));
        var z = Vector3.Normalize(houseZ - (Vector3.Dot(houseZ, y) * y));
        var x = Vector3.Cross(y, z);
        return cylinder.Base + (local.X * x) + (local.Y * y) + (local.Z * z);
    }

    private static float DistanceToLine(Vector3 point, Vector3 origin, Vector3 unitDirection)
    {
        var offset = point - origin;
        return (offset - (Vector3.Dot(offset, unitDirection) * unitDirection)).Length();
    }
}
