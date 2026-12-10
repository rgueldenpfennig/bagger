using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class JointTests
{
    private const float Degrees = MathF.PI / 180f;

    [TestMethod]
    public void Limited_ClampsToItsRange()
    {
        var joint = JointDefinition.Limited(JointKind.Boom, Vector3.UnitZ, -1f, 1f, 0.5f);

        Assert.IsTrue(joint.IsLimited);
        Assert.AreEqual(-1f, joint.Clamp(-3f));
        Assert.AreEqual(1f, joint.Clamp(2f));
        Assert.AreEqual(0.25f, joint.Clamp(0.25f));
    }

    [TestMethod]
    [DataRow(-2f)]
    [DataRow(2f)]
    public void Limited_RejectsDefaultOutsideTheRange(float defaultAngle)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => JointDefinition.Limited(JointKind.Tool, Vector3.UnitZ, -1f, 1f, defaultAngle));
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(190f, -170f)]
    [DataRow(-190f, 170f)]
    [DataRow(720f + 30f, 30f)]
    [DataRow(-180f, 180f)]
    public void Unlimited_WrapsIntoMinusPiToPi(float degrees, float expected)
    {
        var swing = JointDefinition.Unlimited(JointKind.Swing, Vector3.UnitY);

        Assert.IsFalse(swing.IsLimited);
        Assert.AreEqual(expected * Degrees, swing.Clamp(degrees * Degrees), 1e-4f);
    }

    [TestMethod]
    public void Rotation_TurnsAboutTheAxis()
    {
        var pitch = JointDefinition.Limited(JointKind.Boom, Vector3.UnitZ, -2f, 2f, 0f);

        var raised = Vector3.Transform(Vector3.UnitX, pitch.Rotation(MathF.PI / 2));

        AssertVector(Vector3.UnitY, raised);
    }

    [TestMethod]
    public void JointAngles_IndexerAndWithAddressEveryJoint()
    {
        var angles = new JointAngles(1, 2, 3, 4);

        Assert.AreEqual(1f, angles[JointKind.Swing]);
        Assert.AreEqual(2f, angles[JointKind.Boom]);
        Assert.AreEqual(3f, angles[JointKind.Stick]);
        Assert.AreEqual(4f, angles[JointKind.Tool]);
        Assert.AreEqual(new JointAngles(9, 2, 3, 4), angles.With(JointKind.Swing, 9));
        Assert.AreEqual(new JointAngles(1, 9, 3, 4), angles.With(JointKind.Boom, 9));
        Assert.AreEqual(new JointAngles(1, 2, 9, 4), angles.With(JointKind.Stick, 9));
        Assert.AreEqual(new JointAngles(1, 2, 3, 9), angles.With(JointKind.Tool, 9));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => angles[(JointKind)9]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => angles.With((JointKind)9, 0));
    }

    internal static void AssertVector(Vector3 expected, Vector3 actual, float tolerance = 1e-3f, string? message = null) =>
        Assert.IsLessThanOrEqualTo(tolerance, Vector3.Distance(expected, actual), $"{message} Expected {expected}, got {actual}.");
}

[TestClass]
public sealed class MountPointTests
{
    [TestMethod]
    public void Attach_RigidMount_OffsetsTheParentFrame()
    {
        var mount = new MountPoint("rigid", new Vector3(1, 2, 3));
        var parent = Matrix4x4.CreateTranslation(10, 0, 0);

        var child = mount.Attach(parent, angle: 1.5f);

        JointTests.AssertVector(new Vector3(11, 2, 3), Vector3.Transform(Vector3.Zero, child));
        JointTests.AssertVector(new Vector3(12, 2, 3), Vector3.Transform(Vector3.UnitX, child), message: "A rigid mount ignores the angle.");
    }

    [TestMethod]
    public void Attach_ChainsMountFramesAndJoints()
    {
        // Undercarriage turned left by 90°, ring at 1 m; house swung another 90°; boom pin 1 m ahead, boom raised 90°.
        var ring = new MountPoint("ring", new Vector3(0, 1, 0), JointDefinition.Unlimited(JointKind.Swing, Vector3.UnitY));
        var pin = new MountPoint("pin", new Vector3(1, 0, 0), JointDefinition.Limited(JointKind.Boom, Vector3.UnitZ, -2, 2, 0));
        var undercarriage = Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(5, 0, 5);

        var house = ring.Attach(undercarriage, MathF.PI / 2);
        var boom = pin.Attach(house, MathF.PI / 2);

        JointTests.AssertVector(new Vector3(5, 1, 5), Vector3.Transform(Vector3.Zero, house));
        JointTests.AssertVector(new Vector3(4, 1, 5), Vector3.Transform(Vector3.UnitX, house), message: "House +X faces world −X after 180° of yaw.");
        JointTests.AssertVector(new Vector3(4, 1, 5), Vector3.Transform(Vector3.Zero, boom));
        JointTests.AssertVector(new Vector3(4, 2, 5), Vector3.Transform(Vector3.UnitX, boom), message: "The raised boom points up.");
    }

    [TestMethod]
    public void LocalTransform_AppliesOrientationThenPosition()
    {
        var mount = new MountPoint("tilted", new Vector3(0, 1, 0)) { Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2) };

        JointTests.AssertVector(new Vector3(0, 2, 0), Vector3.Transform(Vector3.UnitX, mount.LocalTransform));
    }
}

[TestClass]
public sealed class BoundingBoxTests
{
    [TestMethod]
    public void Contains_HonorsTolerance()
    {
        var box = new BoundingBox(Vector3.Zero, Vector3.One);

        Assert.IsTrue(box.Contains(new Vector3(0.5f)));
        Assert.IsFalse(box.Contains(new Vector3(1.01f, 0.5f, 0.5f)));
        Assert.IsTrue(box.Contains(new Vector3(1.01f, 0.5f, 0.5f), tolerance: 0.02f));
        Assert.IsFalse(box.Contains(new Vector3(0.5f, -0.1f, 0.5f)));
        Assert.IsFalse(box.Contains(new Vector3(0.5f, 0.5f, 2f)));
    }

    [TestMethod]
    public void UnionAndSize_CoverBothBoxes()
    {
        var union = new BoundingBox(Vector3.Zero, Vector3.One).Union(new BoundingBox(new Vector3(-1, 0.5f, 0), new Vector3(0, 3, 0.5f)));

        Assert.AreEqual(new BoundingBox(new Vector3(-1, 0, 0), new Vector3(1, 3, 1)), union);
        Assert.AreEqual(new Vector3(2, 3, 1), union.Size);
    }

    [TestMethod]
    public void Transform_ContainsEveryTransformedCornerTightly()
    {
        var box = new BoundingBox(new Vector3(-1, 0, -2), new Vector3(3, 1, 2));
        var transform = Matrix4x4.CreateScale(0.5f) * Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateRotationX(-0.3f) * Matrix4x4.CreateTranslation(4, -1, 2);

        var placed = box.Transform(transform);

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < 8; i++)
        {
            var corner = Vector3.Transform(new Vector3((i & 1) == 0 ? box.Min.X : box.Max.X, (i & 2) == 0 ? box.Min.Y : box.Max.Y, (i & 4) == 0 ? box.Min.Z : box.Max.Z), transform);
            min = Vector3.Min(min, corner);
            max = Vector3.Max(max, corner);
        }

        JointTests.AssertVector(min, placed.Min);
        JointTests.AssertVector(max, placed.Max);
    }

    [TestMethod]
    public void Transform_ByATranslation_MovesTheBox() =>
        Assert.AreEqual(new BoundingBox(new Vector3(1, 2, 3), new Vector3(2, 3, 4)), new BoundingBox(Vector3.Zero, Vector3.One).Transform(Matrix4x4.CreateTranslation(1, 2, 3)));
}

[TestClass]
public sealed class ExcavatorDefinitionTests
{
    internal static ExcavatorDefinition Default(Undercarriage? undercarriage = null, ITool? tool = null) =>
        ExcavatorDefinition.Create(undercarriage ?? BuiltInParts.Tracked, BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick, tool ?? BuiltInParts.Bucket);

    internal static Bucket MiniBucket { get; } = BuiltInParts.Bucket with { Id = "mini-bucket", CouplerClass = "3t" };

    [TestMethod]
    public void Create_AssemblesTheComponents()
    {
        var definition = Default();

        Assert.AreSame(BuiltInParts.Tracked, definition.Undercarriage);
        Assert.AreSame(BuiltInParts.House, definition.UpperStructure);
        Assert.AreSame(BuiltInParts.Boom, definition.Boom);
        Assert.AreSame(BuiltInParts.Stick, definition.Stick);
        Assert.AreSame(BuiltInParts.Bucket, definition.Tool);
        Assert.AreSame(BuiltInParts.House, definition[ComponentKind.UpperStructure]);
        Assert.AreSame(BuiltInParts.Bucket, definition[ComponentKind.Tool]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => definition[(ComponentKind)9]);
    }

    [TestMethod]
    public void Joints_ComeFromTheMountPointsInKindOrder()
    {
        var definition = Default();

        CollectionAssert.AreEqual(Enum.GetValues<JointKind>(), definition.Joints.Select(joint => joint.Kind).ToArray());
        Assert.AreSame(BuiltInParts.House.BoomJoint, definition.GetJoint(JointKind.Boom));
        Assert.AreSame(BuiltInParts.Boom.StickJoint, definition.GetJoint(JointKind.Stick));
        Assert.AreSame(BuiltInParts.Stick.ToolJoint, definition.GetJoint(JointKind.Tool));
        Assert.IsFalse(definition.GetJoint(JointKind.Swing).IsLimited);
        Assert.AreEqual(Vector3.UnitY, definition.GetJoint(JointKind.Swing).Axis);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => definition.GetJoint((JointKind)9));
    }

    [TestMethod]
    public void DefaultJointAngles_AreEachJointsDefault()
    {
        var definition = Default();

        var angles = definition.DefaultJointAngles;

        foreach (var joint in definition.Joints)
        {
            Assert.AreEqual(joint.DefaultAngle, angles[joint.Kind]);
        }
    }

    [TestMethod]
    public void Clamp_LimitsEveryJoint()
    {
        var definition = Default();

        var clamped = definition.Clamp(new JointAngles(4 * MathF.PI, 10, -10, 10));

        Assert.AreEqual(0f, clamped.Swing, 1e-4f);
        Assert.AreEqual(definition.GetJoint(JointKind.Boom).MaxAngle, clamped.Boom);
        Assert.AreEqual(definition.GetJoint(JointKind.Stick).MinAngle, clamped.Stick);
        Assert.AreEqual(definition.GetJoint(JointKind.Tool).MaxAngle, clamped.Tool);
    }

    [TestMethod]
    public void Validate_ValidCombinations_HaveNoErrors()
    {
        foreach (var undercarriage in PartsCatalog.Default.Undercarriages)
        {
            foreach (var tool in PartsCatalog.Default.Tools)
            {
                Assert.IsEmpty(ExcavatorDefinition.Validate(undercarriage, BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick, tool));
            }
        }
    }

    [TestMethod]
    public void Validate_ReportsEveryMissingComponent()
    {
        var errors = ExcavatorDefinition.Validate(null, null, null, null, null);

        CollectionAssert.AreEqual(Enum.GetValues<ComponentKind>(), errors.Select(error => error.Component).ToArray());
        Assert.IsTrue(errors.All(error => error.Problem == DefinitionProblem.MissingComponent && error.PartId is null));
        Assert.AreEqual("The Boom is missing.", errors[2].Message);
    }

    [TestMethod]
    public void Validate_RejectsToolWithAnotherCouplerClass()
    {
        var error = ExcavatorDefinition.Validate(BuiltInParts.Tracked, BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick, MiniBucket).Single();

        Assert.AreEqual(DefinitionProblem.CouplerMismatch, error.Problem);
        Assert.AreEqual(ComponentKind.Tool, error.Component);
        Assert.AreEqual("mini-bucket", error.PartId);
        Assert.AreEqual(BuiltInParts.Bucket.NameKey, error.PartNameKey);
        Assert.AreEqual("Tool 'mini-bucket' has coupler class '3t', but stick 'stick' has a '20t' quick coupler.", error.Message);
    }

    [TestMethod]
    public void TryCreate_Invalid_ReturnsFalseAndErrors()
    {
        var created = ExcavatorDefinition.TryCreate(BuiltInParts.Wheeled, BuiltInParts.House, null, BuiltInParts.Stick, BuiltInParts.Bucket, out var definition, out var errors);

        Assert.IsFalse(created);
        Assert.IsNull(definition);
        Assert.AreEqual(ComponentKind.Boom, errors.Single().Component);
    }

    [TestMethod]
    public void Create_Invalid_ThrowsWithEveryReason()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => ExcavatorDefinition.Create(null, BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick, MiniBucket));

        Assert.AreEqual("Invalid excavator: The Undercarriage is missing. Tool 'mini-bucket' has coupler class '3t', but stick 'stick' has a '20t' quick coupler.", exception.Message);
    }

    [TestMethod]
    public void WithTool_SwapsOnlyTheTool()
    {
        var definition = Default(BuiltInParts.Wheeled);

        var ditch = definition.WithTool(BuiltInParts.DitchBucket);

        Assert.AreSame(BuiltInParts.DitchBucket, ditch.Tool);
        Assert.AreSame(BuiltInParts.Wheeled, ditch.Undercarriage);
        Assert.AreSame(BuiltInParts.Bucket, definition.Tool, "Definitions are immutable.");
        Assert.ThrowsExactly<ArgumentException>(() => definition.WithTool(MiniBucket));
    }

    [TestMethod]
    public void Cylinders_AreTwoBoomOneStickOneTool()
    {
        var cylinders = Default().Cylinders;

        CollectionAssert.AreEqual(new[] { "boom-left", "boom-right", "stick", "tool" }, cylinders.Select(c => c.Name).ToArray());
        Assert.AreEqual(-cylinders[1].BaseAnchor.Z, cylinders[0].BaseAnchor.Z, "The boom cylinders are mirrored.");
        Assert.AreEqual(ComponentKind.Tool, cylinders[3].RodFrame);
        Assert.AreEqual(BuiltInParts.Stick.ToolLinkPin, cylinders[3].RodAnchor);
    }
}

[TestClass]
public sealed class BuiltInPartsTests
{
    [TestMethod]
    public void Tracked_Is15To20TonClass()
    {
        var tracked = BuiltInParts.Tracked;

        Assert.AreEqual(3.9f, tracked.Length);
        Assert.AreEqual(2.5f, tracked.TrackGauge);
        Assert.AreEqual(0.6f, tracked.ShoeWidth);
        JointTests.AssertVector(new Vector3(3.9f, 0.95f, 3.1f), tracked.Bounds.Size, 1e-5f);
        Assert.AreEqual(MountPointNames.SlewingRing, tracked.MountPoints.Single().Name);
        Assert.AreEqual(ComponentKind.Undercarriage, tracked.Kind);
    }

    [TestMethod]
    public void Wheeled_HasFourWheelsOnA26MeterWheelbase()
    {
        var wheeled = BuiltInParts.Wheeled;

        Assert.AreEqual(2.6f, wheeled.Wheelbase);
        Assert.HasCount(WheeledUndercarriage.WheelCount, wheeled.WheelCenters);
        Assert.AreEqual(2.6f, wheeled.WheelCenters[0].X - wheeled.WheelCenters[2].X, 1e-6f);
        JointTests.AssertVector(new Vector3(3.7f, 1.3f, 2.5f), wheeled.Bounds.Size, 1e-5f);
    }

    [TestMethod]
    public void House_SpansTailToFront()
    {
        var house = BuiltInParts.House;

        Assert.AreEqual(new BoundingBox(new Vector3(-2.75f, 0, -1.25f), new Vector3(1.25f, 1.95f, 1.25f)), house.Bounds);
        Assert.AreEqual(MountPointNames.BoomPin, house.MountPoints.Single().Name);
        Assert.AreEqual(ComponentKind.UpperStructure, house.Kind);
    }

    [TestMethod]
    public void Arm_HasBoomAndStickLengths()
    {
        Assert.AreEqual(5.2f, BuiltInParts.Boom.Length);
        Assert.AreEqual(new Vector3(5.2f, 0, 0), BuiltInParts.Boom.StickMount.Position);
        Assert.AreEqual(2.6f, BuiltInParts.Stick.Length);
        Assert.AreEqual(new Vector3(2.6f, 0, 0), BuiltInParts.Stick.CouplerMount.Position);
        Assert.AreEqual(ComponentKind.Boom, BuiltInParts.Boom.Kind);
        Assert.AreEqual(ComponentKind.Stick, BuiltInParts.Stick.Kind);
        Assert.AreEqual(MountPointNames.StickPin, BuiltInParts.Boom.MountPoints.Single().Name);
        Assert.AreEqual(MountPointNames.Coupler, BuiltInParts.Stick.MountPoints.Single().Name);
    }

    [TestMethod]
    public void Buckets_MatchTheirSpecs()
    {
        var bucket = BuiltInParts.Bucket;
        var ditch = BuiltInParts.DitchBucket;

        Assert.AreEqual((1.0f, 0.7f, 5), (bucket.Width, bucket.Capacity, bucket.TeethCount));
        Assert.AreEqual((1.8f, 0.9f), (ditch.Width, ditch.Capacity));
        Assert.AreEqual(bucket.Width, bucket.Bounds.Size.Z, 1e-6f);
        Assert.AreEqual(ditch.Width, ditch.Bounds.Size.Z, 1e-6f);
        Assert.AreEqual(new Vector3(bucket.Profile.TipRadius, 0, 0), bucket.TipPosition);
        Assert.AreEqual(new Vector3(ditch.Profile.TipRadius, 0, 0), ditch.TipPosition);
        Assert.AreEqual(MountPointNames.CuttingEdge, bucket.MountPoints.Single().Name);
        Assert.AreEqual(ditch.TipPosition, ditch.MountPoints.Single().Position);
        Assert.AreEqual(ComponentKind.Tool, ditch.Kind);
        Assert.AreEqual(BuiltInParts.CouplerClass, ditch.CouplerClass);
    }

    [TestMethod]
    public void CylinderSpecs_HaveAPositiveStroke()
    {
        foreach (var spec in new[] { BuiltInParts.Boom.BoomCylinder, BuiltInParts.Boom.StickCylinder, BuiltInParts.Stick.ToolCylinder })
        {
            Assert.IsGreaterThan(0f, spec.Stroke);
        }
    }
}

[TestClass]
public sealed class PartsCatalogTests
{
    [TestMethod]
    public void Default_ListsTheBuiltInUndercarriagesAndTools()
    {
        var catalog = PartsCatalog.Default;

        CollectionAssert.AreEqual(new[] { "tracked", "wheeled" }, catalog.Undercarriages.Select(part => part.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "part.undercarriage.tracked", "part.undercarriage.wheeled" }, catalog.Undercarriages.Select(part => part.NameKey).ToArray());
        CollectionAssert.AreEqual(new[] { "bucket", "ditch-bucket" }, catalog.Tools.Select(part => part.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "part.tool.bucket", "part.tool.ditchBucket" }, catalog.Tools.Select(part => part.NameKey).ToArray());
        Assert.AreSame(BuiltInParts.House, catalog.UpperStructure);
        Assert.AreSame(BuiltInParts.Boom, catalog.Boom);
        Assert.AreSame(BuiltInParts.Stick, catalog.Stick);
        Assert.AreEqual(new ExcavatorSelection("tracked", "bucket"), catalog.DefaultSelection);
    }

    [TestMethod]
    public void Build_UsesTheSelectedParts()
    {
        var definition = PartsCatalog.Default.Build(new ExcavatorSelection("wheeled", "ditch-bucket"));

        Assert.AreSame(BuiltInParts.Wheeled, definition.Undercarriage);
        Assert.AreSame(BuiltInParts.DitchBucket, definition.Tool);
    }

    [TestMethod]
    public void TryBuild_UnknownIds_ReportsEachOne()
    {
        var built = PartsCatalog.Default.TryBuild(new ExcavatorSelection("hover", "laser"), out var definition, out var errors);

        Assert.IsFalse(built);
        Assert.IsNull(definition);
        Assert.HasCount(2, errors);
        Assert.AreEqual((DefinitionProblem.UnknownPart, ComponentKind.Undercarriage, "hover"), (errors[0].Problem, errors[0].Component, errors[0].PartId));
        Assert.AreEqual((DefinitionProblem.UnknownPart, ComponentKind.Tool, "laser"), (errors[1].Problem, errors[1].Component, errors[1].PartId));
        Assert.IsFalse(PartsCatalog.Default.TryBuild(new ExcavatorSelection("tracked", "laser"), out _, out var toolOnly));
        Assert.AreEqual(ComponentKind.Tool, toolOnly.Single().Component);
    }

    [TestMethod]
    public void TryBuild_IncompatibleTool_ReportsCouplerMismatch()
    {
        var catalog = CatalogWithMiniBucket();

        var built = catalog.TryBuild(new ExcavatorSelection("tracked", "mini-bucket"), out _, out var errors);

        Assert.IsFalse(built);
        Assert.AreEqual(DefinitionProblem.CouplerMismatch, errors.Single().Problem);
        var exception = Assert.ThrowsExactly<ArgumentException>(() => catalog.Build(new ExcavatorSelection("tracked", "mini-bucket")));
        Assert.StartsWith("Invalid selection: Tool 'mini-bucket'", exception.Message);
    }

    [TestMethod]
    public void Find_ReturnsNullForUnknownIds()
    {
        Assert.AreSame(BuiltInParts.Wheeled, PartsCatalog.Default.FindUndercarriage("wheeled"));
        Assert.IsNull(PartsCatalog.Default.FindUndercarriage("bucket"));
        Assert.AreSame(BuiltInParts.DitchBucket, PartsCatalog.Default.FindTool("ditch-bucket"));
        Assert.IsNull(PartsCatalog.Default.FindTool("tracked"));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyDuplicateOrMissingParts()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new PartsCatalog([], [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentException>(() => new PartsCatalog([BuiltInParts.Tracked, BuiltInParts.Tracked], [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentException>(() => new PartsCatalog([BuiltInParts.Tracked], [null!], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PartsCatalog(null!, [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PartsCatalog([BuiltInParts.Tracked], [BuiltInParts.Bucket], null!, BuiltInParts.Boom, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PartsCatalog([BuiltInParts.Tracked], [BuiltInParts.Bucket], BuiltInParts.House, null!, BuiltInParts.Stick));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PartsCatalog([BuiltInParts.Tracked], [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => PartsCatalog.Default.TryBuild(null!, out _, out _));
    }

    /// <summary>The default parts plus a tool that does not fit the stick.</summary>
    internal static PartsCatalog CatalogWithMiniBucket() => new(
        [BuiltInParts.Tracked, BuiltInParts.Wheeled],
        [BuiltInParts.Bucket, BuiltInParts.DitchBucket, ExcavatorDefinitionTests.MiniBucket],
        BuiltInParts.House,
        BuiltInParts.Boom,
        BuiltInParts.Stick);
}
