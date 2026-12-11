using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ToolLoadTests
{
    private const float Dt = 1f / 60;
    private const double VolumeTolerance = 1e-9;

    [TestMethod]
    public void BucketDigging_CuttingBoxSpansTheOpeningAndReachesIntoTheShell()
    {
        var profile = BuiltInParts.Bucket.Profile;
        var digging = BuiltInParts.Bucket.Digging;
        var box = digging.CuttingShape;
        var inside = new Vector2(profile.TipRadius * 0.5f, profile.ShellDepth * 0.3f);

        Assert.IsTrue(box.Contains(new Vector3(Vector2.Lerp(profile.OpeningEdge, profile.Tip, 0.5f), 0)), "The middle of the opening.");
        Assert.IsTrue(box.Contains(new Vector3(inside, 0)), "The inside of the shell.");
        Assert.IsTrue(box.Contains(new Vector3(profile.Back, 0) - (new Vector3(digging.OpeningNormal.X, digging.OpeningNormal.Y, 0) * -0.01f)), "Reaches the back of the shell.");
        Assert.IsFalse(box.Contains(new Vector3(Vector2.Lerp(profile.OpeningEdge, profile.Tip, 0.5f), 0) + (digging.OpeningNormal * 0.05f)), "Nothing in front of the opening.");
        Assert.AreEqual((BuiltInParts.Bucket.Width / 2) - BucketProfile.PlateThickness, box.HalfExtents.Z, 1e-6f, "Between the side plates.");
        Assert.AreEqual(1f, digging.OpeningNormal.Length(), 1e-6f);
        Assert.IsLessThan(0f, Vector2.Dot(new Vector2(digging.OpeningNormal.X, digging.OpeningNormal.Y), inside - profile.OpeningEdge), "The opening faces away from the shell.");
        Assert.AreEqual(BuiltInParts.Bucket.Digging, BuiltInParts.Bucket.Digging, "Derived from the profile, so equal every time.");
        Assert.AreEqual(BuiltInParts.Bucket.Digging.GetHashCode(), BuiltInParts.Bucket.Digging.GetHashCode());
        Assert.AreNotEqual(BuiltInParts.Bucket.Digging, BuiltInParts.DitchBucket.Digging);
        Assert.AreNotEqual(digging, digging with { Outline = [.. digging.Outline.Take(5)] }, "Every outline point counts.");
        Assert.IsFalse(digging.Equals(null));
        Assert.IsGreaterThan(box.HalfExtents.Z, BuiltInParts.DitchBucket.Digging.CuttingShape.HalfExtents.Z, "The ditch bucket is wider.");
    }

    [TestMethod]
    public void BucketOutline_IsTheProfilesCornersOnBothSidePlates()
    {
        var profile = BuiltInParts.Bucket.Profile;
        var width = BuiltInParts.Bucket.Width;

        var outline = BuiltInParts.Bucket.Digging.Outline;

        Assert.HasCount(10, outline);
        for (var k = 0; k < 5; k++)
        {
            Assert.AreEqual(new Vector3(profile.Corners[k], -width / 2), outline[k]);
            Assert.AreEqual(new Vector3(profile.Corners[k], width / 2), outline[k + 5]);
        }

        Assert.AreEqual(BuiltInParts.DitchBucket.Width / 2, BuiltInParts.DitchBucket.Digging.Outline[^1].Z, "Each bucket's own width.");
    }

    [TestMethod]
    public void Step_InOneStep_TakesTheSliceTheCuttingEdgeSweeps()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;
        var load = new ToolLoad();
        var tool = BuiltInParts.Bucket;
        var speed = 1.2f;

        // The bucket already sits 0.3 m deep in the soil, with much more soil inside its cutting box than one step takes.
        var placed = AtDepth(tool, 0, 0.3f);
        Assert.IsGreaterThan(0.1, soil.VolumeInside(tool.Digging!.CuttingShape.Transform(placed)));
        load.Step(soil, tool, placed, new Vector3(speed, 0, 0), Dt);

        var swept = tool.Digging.CuttingWidth * 0.3 * speed * Dt;
        Assert.IsTrue(load.IsCutting);
        Assert.AreEqual(0.3f, load.DepthOfCut, 1e-5f);
        Assert.AreEqual(speed, load.CuttingSpeed, 1e-5f);
        Assert.AreEqual(swept * (1 + DigTuning.SweptVolumeTolerance), load.FillVolume, swept * 1e-5, "Width × depth of cut × displacement, plus the tolerance.");
        Assert.AreEqual(before - load.FillVolume, soil.TotalVolume, VolumeTolerance, "The removed soil is in the tool.");
    }

    [TestMethod]
    [DataRow(0.5f)]
    [DataRow(2f)]
    public void Step_DraggingAtAConstantDepthOfCut_FillsAfterTheSweptDistance(float speed)
    {
        // 0.7 m³ / (0.92 m × 0.3 m) ≈ 2.5 m. Centered between two sample rows, the 0.92 m wide box covers four rows of
        // the 0.25 m grid, so the soil under it never runs short.
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;
        var load = new ToolLoad();
        var tool = BuiltInParts.Bucket;
        var expected = tool.Capacity / (tool.Digging!.CuttingWidth * 0.3f);
        var sweptPerStep = tool.Digging.CuttingWidth * 0.3 * speed * Dt;
        var distance = 0f;
        var steps = 0;

        while (load.FillVolume < tool.Capacity - 1e-9 && steps < 10_000)
        {
            var fill = load.FillVolume;
            load.Step(soil, tool, AtDepth(tool, -10 + distance, 0.3f, z: 0.125f), new Vector3(speed, 0, 0), Dt);
            Assert.IsLessThanOrEqualTo(sweptPerStep * (1 + DigTuning.SweptVolumeTolerance + 1e-5), load.FillVolume - fill, $"Step {steps}.");
            Assert.AreEqual(before, soil.TotalVolume + load.FillVolume, 1e-6);
            distance += speed * Dt;
            steps++;
        }

        Assert.AreEqual(tool.Capacity, load.FillVolume, 1e-9);
        Assert.IsInRange(expected * 0.9f, expected * 1.1f, distance, $"Filled after {distance} m, expected about {expected} m.");
        Assert.IsGreaterThan(30, steps, "Gradually, not in one step.");
    }

    [TestMethod]
    public void Step_WithAFullTool_StopsRemovingSoil()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;
        var load = new ToolLoad();

        var cutting = Sweep(load, soil, BuiltInParts.Bucket, from: -6, to: 6, bottom: -0.3f);

        Assert.AreEqual(BuiltInParts.Bucket.Capacity, load.FillVolume, 1e-6);
        Assert.AreEqual(before - load.FillVolume, soil.TotalVolume, VolumeTolerance);
        Assert.IsGreaterThan(0, cutting, "It cut until it was full.");
        Assert.IsFalse(load.IsCutting, "A full tool does not cut.");
        Assert.AreEqual(0f, soil.SurfaceHeight(5, 0), "The rest of the way stays untouched.");
    }

    [TestMethod]
    public void Step_TheDitchBucket_HoldsMoreThanTheBucket()
    {
        var load = new ToolLoad();

        Sweep(load, new HeightfieldSoil(), BuiltInParts.DitchBucket, from: -6, to: 6, bottom: -0.3f);

        Assert.AreEqual(BuiltInParts.DitchBucket.Capacity, load.FillVolume, 1e-6);
        Assert.IsGreaterThan(BuiltInParts.Bucket.Capacity, load.FillVolume);
    }

    [TestMethod]
    public void Step_MovingOutOfTheSoilTooSlowlyOrAboveIt_RemovesNothing()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;
        var load = new ToolLoad();

        Sweep(load, soil, BuiltInParts.Bucket, from: 1, to: -1, bottom: -0.3f);
        Sweep(load, soil, BuiltInParts.Bucket, from: -1, to: -0.98f, bottom: -0.3f, steps: 60);
        Sweep(load, soil, BuiltInParts.Bucket, from: -1, to: 1, bottom: 0.01f);

        Assert.AreEqual(0.0, load.FillVolume, "Backward, at 2 cm/s and above the surface: no cut.");
        Assert.IsFalse(load.IsCutting);
        Assert.AreEqual(before, soil.TotalVolume);
    }

    [TestMethod]
    public void Step_NeverDigsBelowTheFloor()
    {
        var soil = new HeightfieldSoil(new HeightfieldLayout(256, 0.25f, 32, floor: -0.1f));
        var load = new ToolLoad();

        Sweep(load, soil, BuiltInParts.Bucket, from: -1, to: 1, bottom: -0.3f);

        Assert.IsLessThanOrEqualTo(0.1 * (3 * 0.25) * (11 * 0.25), load.FillVolume, "At most the 0.1 m down to the floor.");
        Assert.IsGreaterThan(0.0, load.FillVolume);
        Assert.AreEqual(-0.1f, soil.SurfaceHeight(0, 0), 1e-6f);
    }

    [TestMethod]
    public void Step_ATiltedOpening_PoursTheSoilOutAtTheReleaseRateBelowTheTip()
    {
        var soil = new HeightfieldSoil();
        var load = Filled(soil);
        var total = soil.TotalVolume + load.FillVolume;
        var fill = load.FillVolume;

        load.Step(soil, BuiltInParts.Bucket, Tilted(89, new Vector3(5, 3, 5)), Vector3.Zero, Dt);
        Assert.AreEqual(fill, load.FillVolume, "Up to the hold angle the soil stays.");

        var tilted = Tilted(91, new Vector3(5, 3, 5));
        load.Step(soil, BuiltInParts.Bucket, tilted, Vector3.Zero, Dt);

        Assert.AreEqual(fill - (DigTuning.ReleaseRate * Dt), load.FillVolume, VolumeTolerance);
        Assert.AreEqual(total, soil.TotalVolume + load.FillVolume, VolumeTolerance);
        var tip = Vector3.Transform(BuiltInParts.Bucket.TipPosition, tilted);
        Assert.IsGreaterThan(0f, soil.SurfaceHeight(tip.X, tip.Z), "Deposited below the tip.");
        Assert.AreEqual(0f, soil.SurfaceHeight(tip.X + 1, tip.Z), "A small pile at first.");
    }

    [TestMethod]
    public void Step_PouringOut_EmptiesTheToolExactlyAndConservesTheVolume()
    {
        var soil = new HeightfieldSoil();
        var load = Filled(soil);
        var total = soil.TotalVolume + load.FillVolume;
        var steps = 0;

        while (load.IsHoldingSoil && steps < 1000)
        {
            load.Step(soil, BuiltInParts.Bucket, Tilted(180, new Vector3(5, 3, 5)), Vector3.Zero, Dt);
            steps++;
        }

        Assert.AreEqual(0.0, load.FillVolume);
        Assert.AreEqual((int)Math.Ceiling(BuiltInParts.Bucket.Capacity * 60 / DigTuning.ReleaseRate), steps, "At the release rate.");
        Assert.AreEqual(total, soil.TotalVolume, VolumeTolerance);
    }

    [TestMethod]
    public void Step_ATiltedToolWithItsTipBelowTheSurface_KeepsItsSoil()
    {
        var soil = new HeightfieldSoil();
        var load = Filled(soil);
        var total = soil.TotalVolume + load.FillVolume;
        var fill = load.FillVolume;
        soil.ConsumeDirtyChunks();
        var buried = Tilted(180, new Vector3(5, -1.5f, 5));
        Assert.IsLessThan(0f, Vector3.Transform(BuiltInParts.Bucket.TipPosition, buried).Y, "The cutting edge is underground.");

        load.Step(soil, BuiltInParts.Bucket, buried, Vector3.Zero, Dt);

        Assert.AreEqual(fill, load.FillVolume, "Nothing pours out underground.");
        Assert.AreEqual(total, soil.TotalVolume + load.FillVolume, VolumeTolerance);
        Assert.IsEmpty(soil.ConsumeDirtyChunks());
    }

    [TestMethod]
    public void WouldCut_NeedsRoomAndTheTipMovingAlongTheOpeningFastEnough()
    {
        var soil = new HeightfieldSoil();
        var empty = new ToolLoad();
        var full = Filled(soil);
        var facing = Facing(Vector3.Zero);
        var fast = Vector3.UnitX * (DigTuning.MinCuttingSpeed * 2);

        Assert.IsTrue(empty.WouldCut(BuiltInParts.Bucket, facing, fast), "Opening leading, room left.");
        Assert.IsFalse(empty.WouldCut(BuiltInParts.Bucket, facing, -fast), "Back first.");
        Assert.IsFalse(empty.WouldCut(BuiltInParts.Bucket, facing, fast * 0.25f), "Too slow.");
        Assert.IsFalse(empty.WouldCut(BuiltInParts.Bucket, facing, new Vector3(0, fast.X, 0)), "Across the opening.");
        Assert.IsFalse(full.WouldCut(BuiltInParts.Bucket, facing, fast), "Full.");
        Assert.IsFalse(empty.WouldCut(new NonDiggingTool(), facing, fast), "Does not dig.");
        Assert.ThrowsExactly<ArgumentNullException>(() => empty.WouldCut(null!, facing, fast));
    }

    [TestMethod]
    public void WouldSlice_NeedsTheTipMovingAlongTheOpeningFastEnough_FullOrNot()
    {
        var soil = new HeightfieldSoil();
        var empty = new ToolLoad();
        var full = Filled(soil);
        var facing = Facing(Vector3.Zero);
        var fast = Vector3.UnitX * (DigTuning.MinCuttingSpeed * 2);

        Assert.IsTrue(empty.WouldSlice(BuiltInParts.Bucket, facing, fast), "Opening leading.");
        Assert.IsTrue(full.WouldSlice(BuiltInParts.Bucket, facing, fast), "A full tool slices on.");
        Assert.IsFalse(full.WouldSlice(BuiltInParts.Bucket, facing, -fast), "Back first.");
        Assert.IsFalse(full.WouldSlice(BuiltInParts.Bucket, facing, fast * 0.25f), "Too slow.");
        Assert.IsFalse(full.WouldSlice(new NonDiggingTool(), facing, fast), "Does not dig.");
        Assert.ThrowsExactly<ArgumentNullException>(() => full.WouldSlice(null!, facing, fast));
    }

    [TestMethod]
    public void Step_PouringOutBeyondTheSoil_KeepsTheSoilInTheTool()
    {
        var soil = new HeightfieldSoil();
        var load = Filled(soil);
        var fill = load.FillVolume;

        load.Step(soil, BuiltInParts.Bucket, Tilted(180, new Vector3(40, 3, 0)), Vector3.Zero, Dt);

        Assert.AreEqual(fill, load.FillVolume);
    }

    [TestMethod]
    public void Step_AToolThatDoesNotDig_DoesNothing()
    {
        var soil = new HeightfieldSoil();
        var load = new ToolLoad();
        var tool = new NonDiggingTool();

        load.Step(soil, tool, Facing(Vector3.Zero), Vector3.UnitX, Dt);

        Assert.IsFalse(load.IsCutting);
        Assert.AreEqual(0.0, load.FillVolume);
        Assert.IsEmpty(soil.ConsumeDirtyChunks());
    }

    [TestMethod]
    public void Step_RejectsMissingArgumentsAndNonPositiveSteps()
    {
        var load = new ToolLoad();
        var soil = new HeightfieldSoil();

        Assert.ThrowsExactly<ArgumentNullException>(() => load.Step(null!, BuiltInParts.Bucket, Matrix4x4.Identity, Vector3.Zero, Dt));
        Assert.ThrowsExactly<ArgumentNullException>(() => load.Step(soil, null!, Matrix4x4.Identity, Vector3.Zero, Dt));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => load.Step(soil, BuiltInParts.Bucket, Matrix4x4.Identity, Vector3.Zero, 0));
    }

    // A bucket filled to capacity from `soil` (a long sweep at the far side of the soil).
    private static ToolLoad Filled(HeightfieldSoil soil)
    {
        var load = new ToolLoad();
        Sweep(load, soil, BuiltInParts.Bucket, from: -20, to: -10, bottom: -0.5f, z: -20);
        Assert.AreEqual(BuiltInParts.Bucket.Capacity, load.FillVolume, 1e-6);
        return load;
    }

    // Moves `tool`, its opening facing +X, from x = `from` to `to` (box center) in `steps` equal steps, with the bottom
    // of the cutting box at `bottom`; returns the steps that cut.
    private static int Sweep(ToolLoad load, ISoilVolume soil, ITool tool, float from, float to, float bottom, int steps = 100, float z = 0)
    {
        var centered = tool.Digging!.CuttingShape.Transform(Facing(Vector3.Zero, tool));
        var offset = new Vector3(-centered.Center.X, bottom - centered.Bounds.Min.Y, z - centered.Center.Z);
        var velocity = new Vector3((to - from) / (steps * Dt), 0, 0);
        var cutting = 0;
        for (var step = 0; step <= steps; step++)
        {
            var x = from + ((to - from) * step / steps);
            load.Step(soil, tool, Facing(offset + new Vector3(x, 0, 0), tool), velocity, Dt);
            cutting += load.IsCutting ? 1 : 0;
        }

        return cutting;
    }

    // A tool frame at `position` whose opening faces +X with its cutting edge at the bottom, as when the stick pulls the
    // bucket through the soil (the opening's edge runs vertically).
    internal static Matrix4x4 Facing(Vector3 position, ITool? tool = null)
    {
        var normal = (tool ?? BuiltInParts.Bucket).Digging?.OpeningNormal ?? Vector3.UnitX;
        return Matrix4x4.CreateRotationZ(MathF.PI - MathF.Atan2(normal.Y, normal.X)) * Matrix4x4.CreateRotationY(MathF.PI) * Matrix4x4.CreateTranslation(position);
    }

    // A tool frame whose opening faces +X with its cutting edge `depth` below a surface at 0, at x and z.
    private static Matrix4x4 AtDepth(Bucket tool, float x, float depth, float z = 0)
    {
        var facing = Facing(Vector3.Zero, tool);
        var tip = Vector3.Transform(tool.TipPosition, facing);
        return facing * Matrix4x4.CreateTranslation(new Vector3(x, -depth, z) - tip);
    }

    // A tool frame at `position` whose bucket opening is tilted `degrees` from straight up.
    private static Matrix4x4 Tilted(float degrees, Vector3 position)
    {
        var normal = BuiltInParts.Bucket.Digging.OpeningNormal;
        var up = (MathF.PI / 2) - MathF.Atan2(normal.Y, normal.X);
        return Matrix4x4.CreateRotationZ(up - (degrees * MathF.PI / 180)) * Matrix4x4.CreateTranslation(position);
    }
}
