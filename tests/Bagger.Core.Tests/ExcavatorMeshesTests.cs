using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ExcavatorMeshesTests
{
    private const float Tolerance = 1e-4f;

    public static IEnumerable<object[]> Components =>
    [
        [BuiltInParts.Tracked],
        [BuiltInParts.Wheeled],
        [BuiltInParts.House],
        [BuiltInParts.Boom],
        [BuiltInParts.Stick],
        [BuiltInParts.Bucket],
        [BuiltInParts.DitchBucket],
    ];

    [TestMethod]
    [DynamicData(nameof(Components))]
    public void Build_IsNonEmptyAndInsideTheDeclaredBounds(IExcavatorComponent component)
    {
        var mesh = ExcavatorMeshes.Build(component);

        Assert.IsGreaterThan(0, mesh.TriangleCount);
        AssertInside(mesh, component.Bounds, component.Id);
        MeshAssert.HasUnitNormals(mesh);
    }

    [TestMethod]
    [DynamicData(nameof(Components))]
    public void Build_FillsTheDeclaredBoundsLengthwise(IExcavatorComponent component)
    {
        var mesh = ExcavatorMeshes.Build(component);

        var (min, max) = Extent(mesh);

        // The declared length (X) is what the mesh actually spans, so dimensions in the bounds are real.
        Assert.AreEqual(component.Bounds.Size.X, max.X - min.X, 0.06f, component.Id);
    }

    [TestMethod]
    public void Coupler_IsInsideTheStickCouplerBounds()
    {
        var mesh = ExcavatorMeshes.BuildCoupler(BuiltInParts.Stick);

        Assert.IsGreaterThan(0, mesh.TriangleCount);
        AssertInside(mesh, BuiltInParts.Stick.CouplerBounds, "coupler");
    }

    [TestMethod]
    public void Bucket_HasTeethReachingTheCuttingEdge_DitchBucketHasNone()
    {
        var bucket = ExcavatorMeshes.Build(BuiltInParts.Bucket);
        var ditch = ExcavatorMeshes.Build(BuiltInParts.DitchBucket);

        Assert.AreEqual(BuiltInParts.Bucket.TipPosition.X, Positions(bucket).Where(p => p.Color == ExcavatorPalette.Dark.Linear).Max(p => p.Position.X), Tolerance);
        Assert.AreEqual(BuiltInParts.Bucket.TeethCount, CountColor(bucket, ExcavatorPalette.Dark.Linear) / 18, "Each tooth is a wedge of 18 vertices.");
        Assert.AreEqual(0, CountColor(ditch, ExcavatorPalette.Dark.Linear));
        Assert.IsGreaterThan(Extent(bucket).Max.Z, Extent(ditch).Max.Z, "The ditch bucket is wider.");
    }

    [TestMethod]
    public void Palette_YellowBodyDarkUndercarriageBlackTiresSteelToolGlassCab()
    {
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.House), ExcavatorPalette.Body.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.House), ExcavatorPalette.Glass.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.Tracked), ExcavatorPalette.Track.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.Tracked), ExcavatorPalette.Undercarriage.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.Wheeled), ExcavatorPalette.Tire.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.Boom), ExcavatorPalette.Body.Linear));
        Assert.IsGreaterThan(0, CountColor(ExcavatorMeshes.Build(BuiltInParts.DitchBucket), ExcavatorPalette.Steel.Linear));
    }

    [TestMethod]
    public void House_CabIsLeftFrontAndCounterweightIsAtTheRear()
    {
        var house = BuiltInParts.House;
        var mesh = ExcavatorMeshes.Build(house);

        var glass = Positions(mesh).Where(p => p.Color == ExcavatorPalette.Glass.Linear).Select(p => p.Position).ToArray();

        Assert.IsTrue(glass.All(p => p.Z <= -house.Width / 2 + house.CabWidth + Tolerance), "The cab sits on the left (−Z).");
        Assert.IsTrue(glass.All(p => p.X >= house.FrontLength - house.CabLength - Tolerance), "The cab sits at the front.");
        Assert.AreEqual(-house.TailRadius, Extent(mesh).Min.X, Tolerance, "The counterweight ends the house at the rear.");
    }

    [TestMethod]
    public void House_BlocksAndCabAreChamferedBoxes()
    {
        var mesh = ExcavatorMeshes.Build(BuiltInParts.House);

        // 8 chamfered boxes (deck, counterweight, hood, tank, boom foot bracket, cab body, glass, roof) of 96 vertices
        // and 44 triangles, the smooth exhaust (4n vertices, 4n − 4 triangles) and 2 flat hexagonal bolts (6n, 4n − 4).
        const int Boxes = 8;
        Assert.AreEqual((Boxes * 96) + (4 * ExcavatorMeshes.CylinderSegments) + (2 * 6 * ExcavatorMeshes.BoltSegments), mesh.VertexCount);
        Assert.AreEqual((Boxes * 44) + ((4 * ExcavatorMeshes.CylinderSegments) - 4) + (2 * ((4 * ExcavatorMeshes.BoltSegments) - 4)), mesh.TriangleCount);
        var normals = Enumerable.Range(0, mesh.VertexCount).Where(i => mesh.GetColor(i) != ExcavatorPalette.Dark.Linear).Select(mesh.GetNormal).ToArray();
        Assert.AreEqual(Boxes * 12 * 4, normals.Count(n => AxisComponents(n) == 2), "Every box has 12 bevel strips at 45°.");
        Assert.AreEqual(Boxes * 8 * 3, normals.Count(n => AxisComponents(n) == 3), "… and 8 corner triangles.");
        MeshAssert.HasUnitNormals(mesh);
    }

    [TestMethod]
    public void House_CounterweightHasBroadBevelsAndTwoBoltHeadsOnTop()
    {
        var house = BuiltInParts.House;
        var mesh = ExcavatorMeshes.Build(house);
        var top = house.DeckHeight + house.EngineHoodHeight + 0.05f;
        var rearBevel = Vector3.Normalize(new Vector3(-1, 1, 0));

        var counterweightFront = -house.TailRadius + house.CounterweightLength;
        var bevel = Enumerable.Range(0, mesh.VertexCount)
            .Where(i => Vector3.Distance(mesh.GetNormal(i), rearBevel) < Tolerance && mesh.GetPosition(i).X < counterweightFront)
            .Select(mesh.GetPosition).ToArray();
        var bolts = Positions(mesh).Where(p => p.Color == ExcavatorPalette.Dark.Linear && p.Position.Y > top + Tolerance && p.Position.X < counterweightFront).ToArray();

        Assert.AreEqual(-house.TailRadius, bevel.Min(p => p.X), Tolerance, "The top-rear bevel starts on the back face…");
        Assert.AreEqual(-house.TailRadius + ExcavatorMeshes.CounterweightChamfer, bevel.Max(p => p.X), Tolerance, "… and cuts the chamfer into the top.");
        Assert.AreEqual(top, bevel.Max(p => p.Y), Tolerance);
        Assert.AreEqual(2, bolts.GroupBy(p => MathF.Sign(p.Position.Z)).Count(), "One bolt head on each side.");
        Assert.AreEqual(top + ExcavatorMeshes.BoltHeight, bolts.Max(p => p.Position.Y), Tolerance);
    }

    [TestMethod]
    public void Boom_PinBossesCarryLockBoltsOnBothFaces()
    {
        var boom = BuiltInParts.Boom;
        var mesh = ExcavatorMeshes.Build(boom);

        var bolts = Positions(mesh).Where(p => p.Color == ExcavatorPalette.Steel.Linear && MathF.Abs(p.Position.Z) > (boom.Width / 2) + 0.02f - Tolerance).Select(p => p.Position).ToArray();

        foreach (var pin in (Vector2[])[Vector2.Zero, new Vector2(boom.Length, 0)])
        {
            foreach (var side in (float[])[-1, 1])
            {
                Assert.IsTrue(bolts.Any(p => Vector2.Distance(new Vector2(p.X, p.Y), pin) <= ExcavatorMeshes.BoltRadius + Tolerance && MathF.Sign(p.Z) == side), $"A bolt at {pin} on side {side}.");
            }
        }
    }

    [TestMethod]
    public void Wheeled_HasFourTires()
    {
        var mesh = ExcavatorMeshes.Build(BuiltInParts.Wheeled);

        var tireCenters = Positions(mesh).Where(p => p.Color == ExcavatorPalette.Tire.Linear).Select(p => p.Position)
            .GroupBy(p => (MathF.Sign(p.X), MathF.Sign(p.Z)));

        Assert.AreEqual(WheeledUndercarriage.WheelCount, tireCenters.Count());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void CylinderParts_FitTheStroke(int index)
    {
        var spec = new[] { BuiltInParts.Boom.BoomCylinder, BuiltInParts.Boom.StickCylinder, BuiltInParts.Stick.ToolCylinder }[index];

        var barrel = Extent(ExcavatorMeshes.BuildBarrel(spec));
        var rod = Extent(ExcavatorMeshes.BuildRod(spec));

        Assert.AreEqual(ExcavatorMeshes.BarrelLength(spec), barrel.Max.Y - barrel.Min.Y, Tolerance);
        Assert.AreEqual(ExcavatorMeshes.RodLength(spec), rod.Max.Y - rod.Min.Y, Tolerance);
        Assert.IsLessThan(spec.RetractedLength, ExcavatorMeshes.BarrelLength(spec), "The barrel never reaches past the rod pin.");
        Assert.IsLessThanOrEqualTo(spec.RetractedLength, ExcavatorMeshes.RodLength(spec), "The rod never pokes out behind the base pin.");
        Assert.IsGreaterThan(spec.ExtendedLength, ExcavatorMeshes.BarrelLength(spec) + ExcavatorMeshes.RodLength(spec), "The rod stays in the barrel when extended.");
        Assert.AreEqual(spec.BarrelRadius, barrel.Max.X, Tolerance);
    }

    [TestMethod]
    public void SegmentCounts_RoundPartsAtLeast24CylindersAtLeast16()
    {
        Assert.IsGreaterThanOrEqualTo(24, ExcavatorMeshes.RoundSegments);
        Assert.IsGreaterThanOrEqualTo(16, ExcavatorMeshes.CylinderSegments);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void CylinderParts_AreSmoothTubesWithCylinderSegments(int index)
    {
        var spec = new[] { BuiltInParts.Boom.BoomCylinder, BuiltInParts.Boom.StickCylinder, BuiltInParts.Stick.ToolCylinder }[index];

        foreach (var mesh in (Mesh[])[ExcavatorMeshes.BuildBarrel(spec), ExcavatorMeshes.BuildRod(spec)])
        {
            Assert.AreEqual((4 * ExcavatorMeshes.CylinderSegments) - 4, mesh.TriangleCount);
            Assert.AreEqual(4 * ExcavatorMeshes.CylinderSegments, mesh.VertexCount, "Smooth side walls share their vertices.");
            for (var i = 0; i < 2 * ExcavatorMeshes.CylinderSegments; i++)
            {
                var p = mesh.GetPosition(i);
                var radial = Vector3.Normalize(new Vector3(p.X, 0, p.Z));
                Assert.IsLessThan(Tolerance, Vector3.Distance(radial, mesh.GetNormal(i)), $"Side vertex {i} has a radial normal.");
            }
        }
    }

    [TestMethod]
    public void Wheeled_TiresAreSmoothRoundPartsWithFlatFaces()
    {
        var wheeled = BuiltInParts.Wheeled;
        var mesh = ExcavatorMeshes.Build(wheeled);
        var center = wheeled.WheelCenters[0];

        var tire = Positions(mesh).Select((p, i) => (p.Position, p.Color, Normal: mesh.GetNormal(i)))
            .Where(v => v.Color == ExcavatorPalette.Tire.Linear && Vector2.Distance(new Vector2(v.Position.X, v.Position.Y), new Vector2(center.X, center.Y)) < wheeled.WheelRadius + Tolerance && MathF.Sign(v.Position.Z) == MathF.Sign(center.Z))
            .ToArray();

        var side = tire.Where(v => MathF.Abs(v.Normal.Z) < Tolerance).ToArray();
        var faces = tire.Where(v => MathF.Abs(MathF.Abs(v.Normal.Z) - 1) < Tolerance).ToArray();
        Assert.HasCount(2 * ExcavatorMeshes.RoundSegments, side, "One shared vertex pair per segment on the tread.");
        Assert.HasCount(2 * ExcavatorMeshes.RoundSegments, faces, "Both flat faces.");
        foreach (var v in side)
        {
            var radial = Vector3.Normalize(new Vector3(v.Position.X - center.X, v.Position.Y - center.Y, 0));
            Assert.IsLessThan(Tolerance, Vector3.Distance(radial, v.Normal), "The tread's normals point away from the axle.");
        }
    }

    [TestMethod]
    public void Build_RejectsNullAndUnknownComponents()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((IExcavatorComponent)null!));
        Assert.ThrowsExactly<NotSupportedException>(() => ExcavatorMeshes.Build(new UnknownTool()));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((TrackedUndercarriage)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((WheeledUndercarriage)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((UpperStructure)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((Boom)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.Build((Stick)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.BuildCoupler(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.BarrelLength(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.RodLength(null!));
    }

    internal static (Vector3 Min, Vector3 Max) Extent(Mesh mesh)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            min = Vector3.Min(min, mesh.GetPosition(i));
            max = Vector3.Max(max, mesh.GetPosition(i));
        }

        return (min, max);
    }

    private static void AssertInside(Mesh mesh, BoundingBox bounds, string what)
    {
        for (var i = 0; i < mesh.VertexCount; i++)
        {
            Assert.IsTrue(bounds.Contains(mesh.GetPosition(i), Tolerance), $"{what}: vertex {i} at {mesh.GetPosition(i)} is outside {bounds}.");
        }
    }

    [TestMethod]
    [DataRow("bucket")]
    [DataRow("ditch-bucket")]
    public void BuildFill_IsSoilInsideTheBucketLevelWithTheOpening(string id)
    {
        var tool = PartsCatalog.Default.FindTool(id)!;
        var profile = tool is Bucket bucket ? bucket.Profile : ((DitchBucket)tool).Profile;

        var fill = ExcavatorMeshes.BuildFill(tool);

        Assert.IsGreaterThan(0, fill.VertexCount);
        Assert.AreEqual(fill.VertexCount, CountColor(fill, SoilColors.Soil.Linear));
        AssertInside(fill, tool.Bounds, id);
        MeshAssert.HasUnitNormals(fill);
        var (_, max) = Extent(fill);
        Assert.AreEqual((tool.Width / 2) - BucketProfile.PlateThickness, max.Z, 1e-5f, "Between the side plates.");
        Assert.AreEqual(profile.Tip.X, max.X, 1e-5f, "Up to the cutting edge.");
        Assert.AreEqual(new Vector3(profile.Back, 0), ExcavatorMeshes.FillPivot(tool));
    }

    [TestMethod]
    public void BuildFill_RejectsNullAndToolsWithoutABucket()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => ExcavatorMeshes.BuildFill(new UnknownTool()));
        Assert.ThrowsExactly<NotSupportedException>(() => ExcavatorMeshes.FillPivot(new UnknownTool()));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorMeshes.BuildFill(null!));
    }

    private static IEnumerable<(Vector3 Position, Vector3 Color)> Positions(Mesh mesh) =>
        Enumerable.Range(0, mesh.VertexCount).Select(i => (mesh.GetPosition(i), mesh.GetColor(i)));

    private static int CountColor(Mesh mesh, Vector3 color) => Positions(mesh).Count(p => p.Color == color);

    // How many of the normal's components are non-zero: 1 for a box face, 2 for a 45° bevel, 3 for a corner.
    private static int AxisComponents(Vector3 normal) =>
        (MathF.Abs(normal.X) > Tolerance ? 1 : 0) + (MathF.Abs(normal.Y) > Tolerance ? 1 : 0) + (MathF.Abs(normal.Z) > Tolerance ? 1 : 0);

    private sealed class UnknownTool : ITool
    {
        public string Id => "unknown";

        public string NameKey => "part.tool";

        public ComponentKind Kind => ComponentKind.Tool;

        public BoundingBox Bounds => default;

        public IReadOnlyList<MountPoint> MountPoints => [];

        public string CouplerClass => BuiltInParts.CouplerClass;

        public float Width => 1;

        public float Capacity => 0;

        public Vector3 TipPosition => Vector3.UnitX;

        public ToolDigging? Digging => null;
    }
}

[TestClass]
public sealed class ExcavatorRendererTests
{
    private const int Cylinders = 4;
    private const int HosePieces = Cylinders * 2 * HoseRouting.Pieces;
    private const int InstancesPerExcavator = 5 + 1 + (Cylinders * 2) + HosePieces; // parts, coupler, barrel + rod per cylinder, hoses

    [TestMethod]
    public void AddInstances_AddsEveryPartWithItsTransform()
    {
        var graphics = new FakeGraphicsDevice();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);
        var batch = new InstanceBatch();

        new ExcavatorRenderer().AddInstances(graphics, batch, excavator);

        Assert.AreEqual(InstancesPerExcavator, batch.Count);
        Assert.AreEqual(excavator.Transforms[ComponentKind.Undercarriage], batch.GetModelMatrix(0));
        Assert.AreEqual(excavator.Transforms[ComponentKind.Tool], batch.GetModelMatrix(4));
        Assert.AreEqual(excavator.Transforms[ComponentKind.Tool], batch.GetModelMatrix(5), "The coupler turns with the tool.");
        Assert.AreEqual(13, graphics.Meshes.Count, "5 parts + coupler + a barrel and a rod per cylinder size (the boom pair shares theirs) + the hose piece.");
    }

    [TestMethod]
    public void AddInstances_WhileTheToolHoldsSoil_AddsTheFillScaledByItsShare()
    {
        var graphics = new FakeGraphicsDevice();
        var excavator = DiggingTests.PartlyFilled();
        var batch = new InstanceBatch();

        new ExcavatorRenderer().AddInstances(graphics, batch, excavator);

        Assert.AreEqual(InstancesPerExcavator + 1, batch.Count);
        var fill = batch.GetModelMatrix(InstancesPerExcavator);
        var tool = excavator.Transforms[ComponentKind.Tool];
        var scale = ExcavatorRenderer.FillScale(excavator.FillVolume / BuiltInParts.Bucket.Capacity);
        var pivot = ExcavatorMeshes.FillPivot(BuiltInParts.Bucket);
        var tip = BuiltInParts.Bucket.Profile.Tip;
        JointTests.AssertVector(Vector3.Transform(pivot, tool), Vector3.Transform(pivot, fill), message: "The back of the shell stays put.");
        JointTests.AssertVector(Vector3.Transform(pivot + (scale * (new Vector3(tip, 0) - pivot)), tool), Vector3.Transform(new Vector3(tip, 0), fill), message: "The soil shrinks toward the back.");
        JointTests.AssertVector(Vector3.Transform(pivot + new Vector3(0, 0, 0.3f), tool), Vector3.Transform(pivot + new Vector3(0, 0, 0.3f), fill), message: "It keeps its width.");
        Assert.AreEqual(SoilColors.Soil.Linear, graphics.Meshes[batch.MeshHandles[InstancesPerExcavator]].GetColor(0));
    }

    [TestMethod]
    public void AddInstances_BuildsTheFillMeshOnceWhenFirstNeededAndReusesItAcrossRespawns()
    {
        var graphics = new FakeGraphicsDevice();
        var renderer = new ExcavatorRenderer();
        renderer.AddInstances(graphics, new InstanceBatch(), new Excavator(ExcavatorDefinitionTests.Default(), default));
        var empty = graphics.Meshes.Count;

        renderer.AddInstances(graphics, new InstanceBatch(), DiggingTests.PartlyFilled());
        renderer.AddInstances(graphics, new InstanceBatch(), DiggingTests.PartlyFilled());
        var batch = new InstanceBatch();
        renderer.AddInstances(graphics, batch, DiggingTests.PartlyFilled());

        Assert.AreEqual(empty + 1, graphics.Meshes.Count, "One fill mesh, built when the bucket first held soil.");
        Assert.AreEqual(InstancesPerExcavator + 1, batch.Count);
    }

    [TestMethod]
    public void AddInstances_BoundsContainEveryVertexOfEveryInstance()
    {
        var graphics = new FakeGraphicsDevice();
        var excavator = DiggingTests.PartlyFilled();
        excavator.Pose = new VehiclePose(new Vector3(3, 0.5f, -7), 2.1f) { Pitch = 0.1f };
        var renderer = new ExcavatorRenderer();
        var batch = new InstanceBatch();

        renderer.AddInstances(graphics, batch, excavator);

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < batch.Count; i++)
        {
            var mesh = graphics.Meshes[batch.MeshHandles[i]];
            var model = batch.GetModelMatrix(i);
            for (var v = 0; v < mesh.VertexCount; v++)
            {
                var position = Vector3.Transform(mesh.GetPosition(v), model);
                Assert.IsTrue(renderer.Bounds.Contains(position, tolerance: 1e-4f), $"{position} of instance {i}");
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }
        }

        // Each part's box is placed as a whole, so the bounds are a little larger than the vertices, but not much.
        Assert.IsLessThan(1.5f, Vector3.Distance(min, renderer.Bounds.Min));
        Assert.IsLessThan(1.5f, Vector3.Distance(max, renderer.Bounds.Max));
    }

    [TestMethod]
    public void AddInstances_BoundsFollowTheLastExcavatorOnly()
    {
        var graphics = new FakeGraphicsDevice();
        var renderer = new ExcavatorRenderer();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);
        renderer.AddInstances(graphics, new InstanceBatch(), excavator);
        var atOrigin = renderer.Bounds;

        excavator.Pose = new VehiclePose(new Vector3(20, 0, 0), 0);
        renderer.AddInstances(graphics, new InstanceBatch(), excavator);

        JointTests.AssertVector(atOrigin.Min + new Vector3(20, 0, 0), renderer.Bounds.Min);
        JointTests.AssertVector(atOrigin.Max + new Vector3(20, 0, 0), renderer.Bounds.Max);
    }

    [TestMethod]
    public void MeshBounds_SpanTheVerticesAndAreEmptyForAnEmptyMesh()
    {
        var mesh = new MeshBuilder().AddBox(new Vector3(1, 2, 3), new Vector3(2, 4, 6), Vector3.One).Build();

        Assert.AreEqual(new BoundingBox(new Vector3(0, 0, 0), new Vector3(2, 4, 6)), ExcavatorRenderer.MeshBounds(mesh));
        Assert.AreEqual(default, ExcavatorRenderer.MeshBounds(new MeshBuilder().Build()));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExcavatorRenderer.MeshBounds(null!));
    }

    [TestMethod]
    public void FillScale_IsTheSquareRootOfTheShareClampedToOne()
    {
        Assert.AreEqual(0f, ExcavatorRenderer.FillScale(0));
        Assert.AreEqual(0.5f, ExcavatorRenderer.FillScale(0.25));
        Assert.AreEqual(1f, ExcavatorRenderer.FillScale(1));
        Assert.AreEqual(1f, ExcavatorRenderer.FillScale(1.0000001));
        Assert.AreEqual(0f, ExcavatorRenderer.FillScale(-1e-12));
    }

    [TestMethod]
    public void AddInstances_CylindersRunFromPinToPin()
    {
        var graphics = new FakeGraphicsDevice();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);
        var batch = new InstanceBatch();

        new ExcavatorRenderer().AddInstances(graphics, batch, excavator);

        for (var i = 0; i < 4; i++)
        {
            var cylinder = excavator.Transforms.Cylinders[i];
            var barrel = batch.GetModelMatrix(6 + (2 * i));
            var rod = batch.GetModelMatrix(7 + (2 * i));
            var direction = Vector3.Normalize(cylinder.Rod - cylinder.Base);
            JointTests.AssertVector(cylinder.Base, Vector3.Transform(Vector3.Zero, barrel));
            JointTests.AssertVector(cylinder.Base + direction, Vector3.Transform(Vector3.UnitY, barrel), message: "The barrel points at the rod pin.");
            JointTests.AssertVector(cylinder.Rod, Vector3.Transform(Vector3.Zero, rod));
            JointTests.AssertVector(cylinder.Rod - direction, Vector3.Transform(Vector3.UnitY, rod), message: "The rod points at the base pin.");
            Assert.AreEqual(1f, barrel.GetDeterminant(), 1e-4f, "Cylinder transforms are rigid.");
        }
    }

    [TestMethod]
    public void AddInstances_BuildsMeshesOncePerDeviceAndReusesThemAcrossRespawns()
    {
        var graphics = new FakeGraphicsDevice();
        var renderer = new ExcavatorRenderer();
        var batch = new InstanceBatch();
        var bucket = new Excavator(ExcavatorDefinitionTests.Default(), default);
        var ditch = new Excavator(ExcavatorDefinitionTests.Default(tool: BuiltInParts.DitchBucket), default);

        renderer.AddInstances(graphics, batch, bucket);
        renderer.AddInstances(graphics, batch, bucket);
        renderer.AddInstances(graphics, batch, ditch);
        renderer.AddInstances(graphics, batch, new Excavator(ExcavatorDefinitionTests.Default(), default));

        Assert.AreEqual(14, graphics.Meshes.Count, "Only the ditch bucket was new.");
        Assert.AreEqual(14, renderer.MeshCount);
    }

    [TestMethod]
    public void AddInstances_RecreatesMeshesOnANewDevice()
    {
        var renderer = new ExcavatorRenderer();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);
        renderer.AddInstances(new FakeGraphicsDevice(), new InstanceBatch(), excavator);
        var other = new FakeGraphicsDevice();

        renderer.AddInstances(other, new InstanceBatch(), excavator);

        Assert.AreEqual(13, other.Meshes.Count);
    }

    [TestMethod]
    public void AddInstances_RejectsNullArguments()
    {
        var renderer = new ExcavatorRenderer();
        var excavator = new Excavator(ExcavatorDefinitionTests.Default(), default);

        Assert.ThrowsExactly<ArgumentNullException>(() => renderer.AddInstances(null!, new InstanceBatch(), excavator));
        Assert.ThrowsExactly<ArgumentNullException>(() => renderer.AddInstances(new FakeGraphicsDevice(), null!, excavator));
        Assert.ThrowsExactly<ArgumentNullException>(() => renderer.AddInstances(new FakeGraphicsDevice(), new InstanceBatch(), null!));
    }
}
