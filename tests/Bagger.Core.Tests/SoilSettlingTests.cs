using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SoilSettlingTests
{
    private const double VolumeTolerance = 1e-9;

    // 8 m × 8 m at 1 m spacing (9 × 9 samples) in 2 × 2 chunks of 4 cells, floor at −4 m.
    private static readonly HeightfieldLayout Small = new(8, 1f, 4, -4f);

    [TestMethod]
    public void NewSoil_IsSettledAndSettlingDoesNothing()
    {
        var soil = TestTerrains.Create(TestTerrain.TestPit);

        Assert.IsTrue(soil.IsSettled, "Generated terrain is never steeper than the angle of repose.");
        Assert.AreEqual(0, soil.Settle(budget: 10));
        Assert.IsEmpty(soil.ConsumeDirtyChunks());
    }

    [TestMethod]
    public void Settle_AVerticalPitWall_SlumpsToTheAngleOfReposeAndConservesTheVolume()
    {
        var soil = new HeightfieldSoil();
        soil.Remove(OrientedBox.AxisAligned(new Vector3(-1.1f, -3, -1.1f), new Vector3(1.1f, 1, 1.1f)), 100);
        var before = soil.TotalVolume;
        Assert.IsFalse(soil.IsSettled, "An edit unsettles the soil.");
        Assert.IsGreaterThan(1.0, MaxSlopeExcess(soil), "The pit walls start out vertical.");

        var passes = SettleFully(soil);

        Assert.IsGreaterThan(0, passes);
        Assert.IsLessThanOrEqualTo(HeightfieldSoil.SettleTolerance + 1e-9, MaxSlopeExcess(soil));
        Assert.AreEqual(before, soil.TotalVolume, VolumeTolerance);
        Assert.IsLessThan(-0.5f, soil.SurfaceHeight(0, 0), "The pit is shallower but still there.");
        Assert.IsLessThan(0f, soil.SurfaceHeight(1.5f, 0), "The rim slumped into the pit.");
    }

    [TestMethod]
    public void Settle_APileDumpedInOnePlace_SpreadsToTheAngleOfReposeAndConservesTheVolume()
    {
        var soil = new HeightfieldSoil();
        var before = soil.TotalVolume;
        for (var i = 0; i < 120; i++)
        {
            soil.Deposit(new Vector3(5, 0, 5), 1.0 / 60);
        }

        Assert.IsGreaterThan(0.01, MaxSlopeExcess(soil), "Small cones stacked on one spot are steeper than a pile.");

        SettleFully(soil);

        Assert.IsLessThanOrEqualTo(HeightfieldSoil.SettleTolerance + 1e-9, MaxSlopeExcess(soil));
        Assert.AreEqual(before + 2, soil.TotalVolume, VolumeTolerance);
        Assert.IsGreaterThan(0.5f, soil.SurfaceHeight(5, 5), "Two cubic meters still form a pile.");
    }

    [TestMethod]
    public void Settle_NeverMovesSoilBelowTheFloor()
    {
        var soil = new HeightfieldSoil(Small);
        soil.Remove(OrientedBox.AxisAligned(new Vector3(-0.5f, -10, -0.5f), new Vector3(0.5f, 1, 0.5f)), 100);
        Assert.AreEqual(-4.0, soil.GetHeight(4, 4), "The pit reaches the floor.");

        SettleFully(soil);

        for (var j = 0; j < Small.Samples; j++)
        {
            for (var i = 0; i < Small.Samples; i++)
            {
                Assert.IsGreaterThanOrEqualTo(-4.0, soil.GetHeight(i, j));
            }
        }

        Assert.IsGreaterThan(-4.0, soil.GetHeight(4, 4), "Soil slid into the pit.");
    }

    [TestMethod]
    public void Settle_DoesAtMostTheBudgetPerCallAndMarksTheChangedChunksDirty()
    {
        var soil = new HeightfieldSoil(Small);
        soil.Deposit(new Vector3(0, 0, 0), 20); // a steep pile on the corner of all four chunks
        soil.ConsumeDirtyChunks();

        Assert.AreEqual(0, soil.Settle(budget: 0));
        Assert.AreEqual(1, soil.Settle(budget: 1));
        Assert.AreEqual(2, soil.Settle(budget: 2));
        Assert.IsNotEmpty(soil.ConsumeDirtyChunks(), "Relaxed chunks are re-meshed.");
    }

    [TestMethod]
    public void Settle_OnTheOuterEdge_StaysWithinTheGridAndConservesTheVolume()
    {
        var soil = new HeightfieldSoil(Small);
        soil.Deposit(new Vector3(4, 0, 4), 3);
        soil.Remove(OrientedBox.AxisAligned(new Vector3(-4.1f, -3, -4.1f), new Vector3(-3.9f, 1, 4.1f)), 100);
        var before = soil.TotalVolume;

        SettleFully(soil);

        Assert.AreEqual(before, soil.TotalVolume, VolumeTolerance);
        Assert.IsLessThanOrEqualTo(HeightfieldSoil.SettleTolerance + 1e-9, MaxSlopeExcess(soil));
    }

    [TestMethod]
    public void Settle_IsDeterministic()
    {
        var first = new HeightfieldSoil();
        var second = new HeightfieldSoil();
        foreach (var soil in new[] { first, second })
        {
            soil.Remove(OrientedBox.AxisAligned(new Vector3(-1, -2, -0.6f), new Vector3(2, 1, 0.6f)), 100);
            soil.Deposit(new Vector3(-3, 0, 2), 1.5);
            for (var tick = 0; tick < 30; tick++)
            {
                soil.Settle(budget: 3);
            }
        }

        var layout = first.Layout;
        for (var j = 0; j < layout.Samples; j++)
        {
            for (var i = 0; i < layout.Samples; i++)
            {
                Assert.AreEqual(first.GetHeight(i, j), second.GetHeight(i, j));
            }
        }
    }

    // Settles until done; returns the passes it took.
    internal static int SettleFully(ISoilVolume soil)
    {
        var passes = 0;
        for (var call = 0; call < 100_000 && !soil.IsSettled; call++)
        {
            passes += soil.Settle(budget: 16);
        }

        Assert.IsTrue(soil.IsSettled, "Settling finishes.");
        return passes;
    }

    // How far the steepest pair of neighboring samples (along X, Z and the diagonals) exceeds the angle of repose, in m.
    internal static double MaxSlopeExcess(HeightfieldSoil soil)
    {
        var layout = soil.Layout;
        var slope = Math.Tan(HeightfieldSoil.AngleOfRepose);
        var worst = double.NegativeInfinity;
        for (var j = 0; j < layout.Samples; j++)
        {
            for (var i = 0; i < layout.Samples; i++)
            {
                foreach (var (di, dj) in new[] { (1, 0), (0, 1), (1, 1), (-1, 1) })
                {
                    var (ni, nj) = (i + di, j + dj);
                    if (ni < 0 || ni >= layout.Samples || nj >= layout.Samples)
                    {
                        continue;
                    }

                    var distance = layout.Spacing * Math.Sqrt((di * di) + (dj * dj));
                    worst = Math.Max(worst, Math.Abs(soil.GetHeight(i, j) - soil.GetHeight(ni, nj)) - (slope * distance));
                }
            }
        }

        return worst;
    }
}
