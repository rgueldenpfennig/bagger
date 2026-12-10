using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class HeightfieldSoilTests
{
    private const double VolumeTolerance = 1e-9;

    // 8 m × 8 m at 1 m spacing (9 × 9 samples) in 2 × 2 chunks of 4 cells, floor at −4 m.
    private static readonly HeightfieldLayout Small = new(8, 1f, 4, -4f);

    // A box around the 9 × 9 samples from −1 m to 1 m (on the default 0.25 m grid), from y0 to y1.
    private static OrientedBox CenterBox(float y0, float y1) =>
        OrientedBox.AxisAligned(new Vector3(-1.125f, y0, -1.125f), new Vector3(1.125f, y1, 1.125f));

    // A thin box that only reaches the sample at (x, z) on the default grid.
    private static OrientedBox SampleBox(float x, float z, float depth = 0.5f) =>
        OrientedBox.AxisAligned(new Vector3(x - 0.1f, -depth, z - 0.1f), new Vector3(x + 0.1f, 1, z + 0.1f));

    [TestMethod]
    public void DefaultLayout_Is64MetersAt25CentimetersIn32CellChunks()
    {
        var layout = HeightfieldLayout.Default;

        Assert.AreEqual(257, layout.Samples);
        Assert.AreEqual(8, layout.ChunksPerSide);
        Assert.AreEqual(64f, layout.Size);
        Assert.AreEqual(-32f, layout.Min);
        Assert.AreEqual(-4f, layout.Floor);
        Assert.AreEqual(-31.75f, layout.Coordinate(1));
    }

    [TestMethod]
    public void Layout_RejectsInvalidGrids()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new HeightfieldLayout(0, 1, 4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new HeightfieldLayout(8, 1, 0, 0));
        Assert.ThrowsExactly<ArgumentException>(() => new HeightfieldLayout(10, 1, 4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new HeightfieldLayout(8, 0, 4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new HeightfieldLayout(8, float.PositiveInfinity, 4, 0));
    }

    [TestMethod]
    public void NewSoil_IsFlatAtZeroWithTheFullVolumeAboveTheFloor()
    {
        var soil = new HeightfieldSoil();

        Assert.AreEqual(0f, soil.SurfaceHeight(3.3f, -7.1f));
        Assert.AreEqual(64.0 * 64 * 4, soil.TotalVolume, VolumeTolerance);
        Assert.AreEqual(new BoundingBox(new Vector3(-32, -4, -32), new Vector3(32, 0, 32)), soil.Bounds);
        Assert.HasCount(64, soil.Chunks);
        Assert.AreEqual(new SoilChunkId(0, 0, 0), soil.Chunks[0]);
        Assert.AreEqual(new SoilChunkId(1, 0, 0), soil.Chunks[1], "Ordered by Z, then X.");
        Assert.AreEqual(new SoilChunkId(7, 0, 7), soil.Chunks[63]);
        Assert.IsEmpty(soil.ConsumeDirtyChunks(), "A new soil has nothing to re-mesh.");
    }

    [TestMethod]
    public void NewSoil_NeverStartsBelowTheFloor()
    {
        var soil = new HeightfieldSoil(Small, static (x, _) => x, static (_, _) => -9f);

        Assert.AreEqual(-4.0, soil.GetHeight(0, 0), "x = −4 m.");
        Assert.AreEqual(-4f, soil.GetOriginalHeight(0, 0));
        Assert.AreEqual(4.0, soil.GetHeight(8, 0));
        Assert.AreEqual(4f, soil.Bounds.Max.Y);
    }

    [TestMethod]
    public void OriginalHeight_DefaultsToTheStartingSurface()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => x + z);

        Assert.AreEqual(soil.GetHeight(3, 5), soil.GetOriginalHeight(3, 5));
        Assert.AreEqual(0f, soil.GetOriginalHeight(4, 4));
    }

    [TestMethod]
    public void SampleArea_IsAFullCellInsideHalfOnEdgesAQuarterInCorners()
    {
        var soil = new HeightfieldSoil(Small);

        Assert.AreEqual(1.0, soil.SampleArea(3, 4));
        Assert.AreEqual(0.5, soil.SampleArea(0, 4));
        Assert.AreEqual(0.5, soil.SampleArea(3, 8));
        Assert.AreEqual(0.25, soil.SampleArea(8, 0));
    }

    [TestMethod]
    public void SurfaceHeight_InterpolatesOnTheTwoTrianglesOfACell()
    {
        // Only the (+X, −Z) corner of cell (4, 4) is raised: it belongs to the lower-right triangle only.
        var soil = new HeightfieldSoil(Small, static (x, z) => x == 1 && z == 0 ? 1f : 0f);

        Assert.AreEqual(1f, soil.SurfaceHeight(1, 0));
        Assert.AreEqual(0.5f, soil.SurfaceHeight(0.75f, 0.25f), 1e-6f, "Triangle (0,0)–(1,1)–(1,0): h = fx − fz.");
        Assert.AreEqual(0f, soil.SurfaceHeight(0.25f, 0.75f), "Triangle (0,0)–(0,1)–(1,1) does not touch the raised corner.");
        Assert.AreEqual(0f, soil.SurfaceHeight(0.5f, 0.5f), 1e-6f, "On the diagonal.");
    }

    [TestMethod]
    public void SurfaceHeight_FollowsALinearSlopeExactly()
    {
        var soil = new HeightfieldSoil(Small, static (x, z) => (0.5f * x) - (0.25f * z));

        Assert.AreEqual(0.5f * 1.3f - (0.25f * 2.7f), soil.SurfaceHeight(1.3f, 2.7f), 1e-5f);
        Assert.AreEqual(0.5f * 3.9f - (0.25f * -0.2f), soil.SurfaceHeight(3.9f, -0.2f), 1e-5f);
    }

    [TestMethod]
    public void SurfaceHeight_OutsideTheExtent_UsesTheNearestEdgePoint()
    {
        var soil = new HeightfieldSoil(Small, static (x, _) => x);

        Assert.AreEqual(4f, soil.SurfaceHeight(10, 0));
        Assert.AreEqual(-2f, soil.SurfaceHeight(-2, -10));
        Assert.AreEqual(4f, soil.SurfaceHeight(4, 4), "The far corner.");
    }

    [TestMethod]
    public void IsSolid_IsTrueOnAndBelowTheSurfaceInsideTheExtent()
    {
        var soil = new HeightfieldSoil(Small, static (_, _) => 1f);

        Assert.IsTrue(soil.IsSolid(new Vector3(0, 1, 0)), "On the surface.");
        Assert.IsTrue(soil.IsSolid(new Vector3(2, -3, 1)), "In the soil.");
        Assert.IsTrue(soil.IsSolid(new Vector3(2, -10, 1)), "Below the floor is bedrock.");
        Assert.IsFalse(soil.IsSolid(new Vector3(0, 1.01f, 0)), "Above the surface.");
        Assert.IsFalse(soil.IsSolid(new Vector3(5, 0, 0)), "Beyond the edge (X).");
        Assert.IsFalse(soil.IsSolid(new Vector3(0, 0, -5)), "Beyond the edge (Z).");
    }

    [TestMethod]
    public void Raycast_StraightDown_HitsTheSurfaceWithAnUpNormal()
    {
        var soil = new HeightfieldSoil();

        var hit = soil.Raycast(new SoilRay(new Vector3(1.1f, 10, -2.3f), -Vector3.UnitY), 100, out var result);

        Assert.IsTrue(hit);
        Assert.AreEqual(0f, result.Point.Y, 1e-4f);
        Assert.AreEqual(1.1f, result.Point.X, 1e-6f);
        Assert.AreEqual(10f, result.Distance, 1e-4f);
        Assert.AreEqual(Vector3.UnitY, result.Normal);
    }

    [TestMethod]
    public void Raycast_SlantedOntoASlope_HitsTheSlopeWithItsNormal()
    {
        var soil = new HeightfieldSoil(surface: static (x, _) => 0.5f * x);
        var ray = new SoilRay(new Vector3(-10, 5, 0), new Vector3(1, -1, 0));

        Assert.IsTrue(soil.Raycast(ray, 100, out var hit));

        // x = −10 + s and y = 5 − s meet y = 0.5 x at s = 10 / 1.5.
        Assert.AreEqual(-10f + (10f / 1.5f), hit.Point.X, 1e-3f);
        Assert.AreEqual(0.5f * hit.Point.X, hit.Point.Y, 1e-3f);
        Assert.AreEqual(Vector3.Distance(ray.Origin, hit.Point), hit.Distance, 1e-3f);
        var expected = Vector3.Normalize(new Vector3(-0.5f, 1, 0));
        Assert.IsLessThan(1e-5f, Vector3.Distance(expected, hit.Normal));
    }

    [TestMethod]
    public void Raycast_FromInsideTheSoil_HitsAtTheOrigin()
    {
        var soil = new HeightfieldSoil();

        Assert.IsTrue(soil.Raycast(new SoilRay(new Vector3(0, -1, 0), Vector3.UnitX), 5, out var hit));

        Assert.AreEqual(new SoilHit(new Vector3(0, -1, 0), Vector3.UnitY, 0), hit);
    }

    [TestMethod]
    public void Raycast_MissesWhenPointingAwayOrTooShort()
    {
        var soil = new HeightfieldSoil();

        Assert.IsFalse(soil.Raycast(new SoilRay(new Vector3(0, 1, 0), Vector3.UnitY), 100, out var up));
        Assert.IsFalse(soil.Raycast(new SoilRay(new Vector3(0, 10, 0), -Vector3.UnitY), 9.9f, out _));
        Assert.IsFalse(soil.Raycast(new SoilRay(new Vector3(0, 10, 0), -Vector3.UnitY), 0, out _));
        Assert.AreEqual(default, up);
    }

    [TestMethod]
    public void Raycast_ReachesExactlyTheMaximumDistance()
    {
        var soil = new HeightfieldSoil();

        Assert.IsTrue(soil.Raycast(new SoilRay(new Vector3(0, 1.1f, 0), -Vector3.UnitY), 1.1f, out var hit), "The last step is shortened to the maximum.");
        Assert.AreEqual(1.1f, hit.Distance, 1e-4f);
    }

    [TestMethod]
    public void Ray_RejectsAZeroDirectionAndNormalizesOthers()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SoilRay(Vector3.Zero, Vector3.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SoilRay(Vector3.Zero, new Vector3(float.NaN, 0, 0)));
        Assert.AreEqual(new Vector3(0, 0, 1), new SoilRay(Vector3.Zero, new Vector3(0, 0, 5)).Direction);
        Assert.AreEqual(new Vector3(1, 2, 3), new SoilRay(new Vector3(1, 0, 3), new Vector3(0, 4, 0)).At(2));
    }

    [TestMethod]
    public void VolumeInside_MeasuresTheSoilInsideAShapeAcrossTheSurface()
    {
        var soil = new HeightfieldSoil();

        Assert.AreEqual(2.25 * 2.25 * 2, soil.VolumeInside(CenterBox(-2, 0)), VolumeTolerance, "Wholly inside.");
        Assert.AreEqual(2.25 * 2.25 * 0.5, soil.VolumeInside(CenterBox(-0.5f, 1)), VolumeTolerance, "Partly below the surface.");
        Assert.AreEqual(0.0, soil.VolumeInside(CenterBox(0.25f, 1)), "Above the surface.");
        Assert.AreEqual(2.25 * 2.25 * 1, soil.VolumeInside(CenterBox(-5, -3)), VolumeTolerance, "Only down to the floor.");
        Assert.AreEqual(0.0, soil.VolumeInside(CenterBox(-6, -4.5f)), "Wholly below the floor.");
        Assert.AreEqual(0.0, soil.VolumeInside(OrientedBox.AxisAligned(new Vector3(40, -2, 40), new Vector3(42, 1, 42))), "Outside.");
        Assert.ThrowsExactly<ArgumentNullException>(() => soil.VolumeInside(null!));
    }

    [TestMethod]
    public void VolumeInside_EqualsWhatRemoveTakesAndHasNoSideEffects()
    {
        var soil = new HeightfieldSoil(surface: static (x, z) => 0.3f * MathF.Sin(x) * MathF.Cos(z));
        var shape = new Capsule(new Vector3(-1.5f, -0.2f, 0.3f), new Vector3(1.2f, 0.1f, -0.4f), 0.6f);
        soil.ConsumeDirtyChunks();
        var before = soil.TotalVolume;

        var inside = soil.VolumeInside(shape);

        Assert.AreEqual(before, soil.TotalVolume);
        Assert.IsEmpty(soil.ConsumeDirtyChunks(), "A query changes no chunk.");
        Assert.IsTrue(soil.IsSettled, "A query leaves nothing to settle.");
        Assert.IsGreaterThan(0.0, inside);
        Assert.AreEqual(inside, soil.Remove(shape, maxVolume: 100), VolumeTolerance);
    }

    [TestMethod]
    public void Remove_BoxFromTheSurface_RemovesTheAnalyticVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        var removed = soil.Remove(CenterBox(-1, 1), maxVolume: 100);

        Assert.AreEqual(2.25 * 2.25 * 1, removed, VolumeTolerance, "2.25 m × 2.25 m × 1 m.");
        Assert.AreEqual(before - removed, soil.TotalVolume, VolumeTolerance);
        Assert.AreEqual(-1f, soil.SurfaceHeight(0, 0));
        Assert.AreEqual(-1f, soil.SurfaceHeight(1, -1), "The box's edge samples are inside.");
        Assert.AreEqual(0f, soil.SurfaceHeight(1.25f, 0), "The next sample is outside.");
        Assert.AreEqual(0f, soil.Bounds.Max.Y);
    }

    [TestMethod]
    public void Remove_NeverGoesBelowTheFloor()
    {
        var soil = new HeightfieldSoil();

        var removed = soil.Remove(CenterBox(-10, 1), maxVolume: 100);

        Assert.AreEqual(2.25 * 2.25 * 4, removed, VolumeTolerance, "Only the 4 m down to the floor.");
        Assert.AreEqual(-4f, soil.SurfaceHeight(0, 0));
        Assert.AreEqual(0.0, soil.Remove(CenterBox(-10, 1), 100), "Nothing is left above the floor there.");
    }

    [TestMethod]
    public void Remove_IsCappedAtTheMaximumVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        var removed = soil.Remove(CenterBox(-1, 1), maxVolume: 2);

        Assert.AreEqual(2.0, removed, VolumeTolerance);
        Assert.AreEqual(before - 2, soil.TotalVolume, VolumeTolerance);
        Assert.AreEqual(-2 / 5.0625f, soil.SurfaceHeight(0, 0), 1e-6f, "Every column gives the same share.");
    }

    [TestMethod]
    public void Remove_ABuriedShape_LowersTheColumnsByTheOverlap()
    {
        var soil = new HeightfieldSoil();

        var removed = soil.Remove(CenterBox(-2, -1.5f), maxVolume: 100);

        Assert.AreEqual(2.25 * 2.25 * 0.5, removed, VolumeTolerance);
        Assert.AreEqual(-0.5f, soil.SurfaceHeight(0, 0));
    }

    [TestMethod]
    public void Remove_RemovesNothingAboveTheSurfaceOutsideTheSoilOrWithoutVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        Assert.AreEqual(0.0, soil.Remove(CenterBox(0.5f, 2), 100), "Above the surface.");
        Assert.AreEqual(0.0, soil.Remove(OrientedBox.AxisAligned(new Vector3(40, -2, 40), new Vector3(42, 1, 42)), 100), "Outside.");
        Assert.AreEqual(0.0, soil.Remove(OrientedBox.AxisAligned(new Vector3(0.05f, -2, 0.05f), new Vector3(0.2f, 1, 0.2f)), 100), "Between samples.");
        Assert.AreEqual(0.0, soil.Remove(CenterBox(-1, 1), 0));
        Assert.AreEqual(0.0, soil.Remove(CenterBox(-1, 1), double.NaN));
        Assert.AreEqual(before, soil.TotalVolume);
        Assert.IsEmpty(soil.ConsumeDirtyChunks());
        Assert.ThrowsExactly<ArgumentNullException>(() => soil.Remove(null!, 1));
    }

    [TestMethod]
    public void Remove_WithACapsule_CutsARoundTrench()
    {
        var soil = new HeightfieldSoil();

        var removed = soil.Remove(new Capsule(new Vector3(-2, 0, 0), new Vector3(2, 0, 0), 0.5f), 100);

        Assert.AreEqual(-0.5f, soil.SurfaceHeight(0, 0), 1e-6f);
        Assert.AreEqual(0f, soil.SurfaceHeight(0, 0.75f));
        Assert.IsGreaterThan(0.0, removed);
        Assert.AreEqual(64.0 * 64 * 4 - removed, soil.TotalVolume, VolumeTolerance);
    }

    [TestMethod]
    public void Remove_WithADiagonalCapsule_LeavesTheColumnsItsBoundsCoverButItMisses()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(new Capsule(new Vector3(-1, 0, -1), new Vector3(1, 0, 1), 0.2f), 100);

        Assert.IsLessThan(0f, soil.SurfaceHeight(0.5f, 0.5f));
        Assert.AreEqual(0f, soil.SurfaceHeight(1, -1), "Inside the capsule's bounds, but far from its axis.");
    }

    [TestMethod]
    public void Deposit_AddsExactlyTheVolumeAsAPile()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        var deposited = soil.Deposit(new Vector3(3, 5, -2), 1.5);

        Assert.AreEqual(1.5, deposited);
        Assert.AreEqual(before + 1.5, soil.TotalVolume, VolumeTolerance);
        Assert.IsGreaterThan(0f, soil.SurfaceHeight(3, -2));
        Assert.IsGreaterThan(soil.SurfaceHeight(3.5f, -2), soil.SurfaceHeight(3, -2), "Highest in the middle.");
        Assert.AreEqual(0f, soil.SurfaceHeight(8, -2), "Far away nothing changes.");
        Assert.AreEqual(soil.SurfaceHeight(3, -2), soil.Bounds.Max.Y);
    }

    [TestMethod]
    public void Deposit_AtTheEdge_StillConservesTheVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        soil.Deposit(new Vector3(31.9f, 0, 32), 2);

        Assert.AreEqual(before + 2, soil.TotalVolume, VolumeTolerance);
    }

    [TestMethod]
    public void Deposit_AfterRemove_RestoresTheVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        var removed = soil.Remove(CenterBox(-1, 1), 3.3);
        soil.Deposit(new Vector3(10, 0, 10), removed);

        Assert.AreEqual(before, soil.TotalVolume, VolumeTolerance);
    }

    [TestMethod]
    public void Deposit_OutsideTheSoilOrWithoutVolume_DepositsNothing()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;

        Assert.AreEqual(0.0, soil.Deposit(new Vector3(33, 0, 0), 1));
        Assert.AreEqual(0.0, soil.Deposit(new Vector3(0, 0, -33), 1));
        Assert.AreEqual(0.0, soil.Deposit(Vector3.Zero, 0));
        Assert.AreEqual(0.0, soil.Deposit(Vector3.Zero, -1));
        Assert.AreEqual(0.0, soil.Deposit(Vector3.Zero, double.PositiveInfinity));
        Assert.AreEqual(before, soil.TotalVolume);
        Assert.IsEmpty(soil.ConsumeDirtyChunks());
    }

    [TestMethod]
    public void Edit_InsideAChunk_MarksOnlyThatChunkDirty()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(SampleBox(-28, -28), 100); // sample (16, 16)

        CollectionAssert.AreEqual(new[] { new SoilChunkId(0, 0, 0) }, soil.ConsumeDirtyChunks().ToArray());
    }

    [TestMethod]
    public void Edit_OnAChunkBorder_MarksBothChunksDirty()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(SampleBox(-24, -28), 100); // sample (32, 16): shared by chunks 0 and 1 along X

        CollectionAssert.AreEqual(new[] { new SoilChunkId(0, 0, 0), new SoilChunkId(1, 0, 0) }, soil.ConsumeDirtyChunks().ToArray());
    }

    [TestMethod]
    public void Edit_OnAChunkCorner_MarksAllFourChunksDirty()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(SampleBox(0, 0), 100); // sample (128, 128)

        CollectionAssert.AreEqual(
            new[] { new SoilChunkId(3, 0, 3), new SoilChunkId(4, 0, 3), new SoilChunkId(3, 0, 4), new SoilChunkId(4, 0, 4) },
            soil.ConsumeDirtyChunks().ToArray());
    }

    [TestMethod]
    public void Edit_NextToABorder_AlsoMarksTheNeighborWhoseNormalsChange()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(SampleBox(-23.75f, -28), 100); // sample (33, 16): the border sample's normal changes
        var right = soil.ConsumeDirtyChunks().ToArray();
        soil.Remove(SampleBox(-24.25f, -28), 100); // sample (31, 16)
        var left = soil.ConsumeDirtyChunks().ToArray();
        soil.Remove(SampleBox(-23.5f, -28), 100); // sample (34, 16): two away from the border
        var inside = soil.ConsumeDirtyChunks().ToArray();

        CollectionAssert.AreEqual(new[] { new SoilChunkId(0, 0, 0), new SoilChunkId(1, 0, 0) }, right);
        CollectionAssert.AreEqual(new[] { new SoilChunkId(0, 0, 0), new SoilChunkId(1, 0, 0) }, left);
        CollectionAssert.AreEqual(new[] { new SoilChunkId(1, 0, 0) }, inside);
    }

    [TestMethod]
    public void Edit_OnTheOuterEdge_StaysWithinTheGrid()
    {
        var soil = new HeightfieldSoil();

        soil.Remove(SampleBox(32, 32), 100); // sample (256, 256)

        CollectionAssert.AreEqual(new[] { new SoilChunkId(7, 0, 7) }, soil.ConsumeDirtyChunks().ToArray());
    }

    [TestMethod]
    public void ConsumeDirtyChunks_ClearsTheDirtyChunksAndCollectsRepeatedEditsOnce()
    {
        var soil = new HeightfieldSoil();
        soil.Remove(SampleBox(-28, -28), 100);
        soil.Deposit(new Vector3(-28, 0, -28), 0.01);

        var first = soil.ConsumeDirtyChunks();
        var second = soil.ConsumeDirtyChunks();

        Assert.HasCount(1, first);
        Assert.IsEmpty(second);
        Assert.AreSame(second, soil.ConsumeDirtyChunks(), "Clean soil returns the same empty list (no allocation).");
    }
}
