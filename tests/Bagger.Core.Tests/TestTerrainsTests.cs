using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class TestTerrainsTests
{
    private static double[] Heights(HeightfieldSoil soil)
    {
        var samples = soil.Layout.Samples;
        var heights = new double[samples * samples];
        for (var j = 0; j < samples; j++)
        {
            for (var i = 0; i < samples; i++)
            {
                heights[(j * samples) + i] = soil.GetHeight(i, j);
            }
        }

        return heights;
    }

    [TestMethod]
    public void Create_IsDeterministic()
    {
        foreach (var terrain in Enum.GetValues<TestTerrain>())
        {
            CollectionAssert.AreEqual(Heights(TestTerrains.Create(terrain)), Heights(TestTerrains.Create(terrain)), terrain.ToString());
        }
    }

    [TestMethod]
    public void Flat_IsFlatAtZero()
    {
        var soil = TestTerrains.Create(TestTerrain.Flat);

        Assert.IsTrue(Heights(soil).All(h => h == 0));
        Assert.AreEqual(HeightfieldLayout.Default, soil.Layout);
    }

    [TestMethod]
    public void Slope_IsFlatAtTheSpawnThenRisesToAPlateau()
    {
        var soil = TestTerrains.Create(TestTerrain.TestSlope);

        Assert.AreEqual(0f, soil.SurfaceHeight(0, 0));
        Assert.AreEqual(0f, soil.SurfaceHeight(TestTerrains.SlopeStart, 5));
        Assert.AreEqual(TestTerrains.SlopeGrade * 4, soil.SurfaceHeight(TestTerrains.SlopeStart + 4, -3), 1e-5f);
        Assert.AreEqual(TestTerrains.SlopeGrade * 16, soil.SurfaceHeight(30, 0), 1e-5f, "The plateau.");
        Assert.AreEqual(soil.GetHeight(100, 3), soil.GetOriginalHeight(100, 3), 1e-6, "The slope is the untouched surface.");
    }

    [TestMethod]
    public void Pit_IsDugOutOfTheFlatSurfaceAheadOfTheSpawn()
    {
        var soil = TestTerrains.Create(TestTerrain.TestPit);
        var center = TestTerrains.PitCenter;

        Assert.AreEqual(0f, soil.SurfaceHeight(0, 0));
        Assert.AreEqual(-TestTerrains.PitDepth, soil.SurfaceHeight(center.X, center.Y));
        Assert.AreEqual(-TestTerrains.PitDepth, soil.SurfaceHeight(center.X + 2.5f, center.Y));
        Assert.AreEqual(-TestTerrains.PitDepth / 2, soil.SurfaceHeight(center.X, center.Y - 4.5f), 1e-5f, "Halfway down the wall.");
        Assert.AreEqual(0f, soil.SurfaceHeight(center.X - 7, center.Y));
        Assert.AreEqual(0f, soil.GetOriginalHeight(176, 128), "Measured from the flat surface, so the pit shows dug soil.");
        Assert.IsLessThan(64.0 * 64 * 4, soil.TotalVolume);
    }

    [TestMethod]
    public void Create_UsesTheGivenLayoutAndRejectsUnknownTerrains()
    {
        var layout = new HeightfieldLayout(8, 1, 4, -4);

        Assert.AreSame(layout, TestTerrains.Create(TestTerrain.TestSlope, layout).Layout);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TestTerrains.Create((TestTerrain)99));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TestTerrains.Name((TestTerrain)99));
    }

    [TestMethod]
    public void NamesRoundTrip()
    {
        Assert.AreEqual("flat", TestTerrains.Name(TestTerrain.Flat));
        Assert.AreEqual("test-slope", TestTerrains.Name(TestTerrain.TestSlope));
        Assert.AreEqual("test-pit", TestTerrains.Name(TestTerrain.TestPit));
        foreach (var terrain in Enum.GetValues<TestTerrain>())
        {
            Assert.IsTrue(TestTerrains.TryParse(TestTerrains.Name(terrain), out var parsed));
            Assert.AreEqual(terrain, parsed);
        }

        Assert.IsFalse(TestTerrains.TryParse("Test-Slope", out var unknown));
        Assert.AreEqual(TestTerrain.Flat, unknown);
        Assert.IsFalse(TestTerrains.TryParse(null, out _));
    }

    [TestMethod]
    public void GameOptions_ReadTheTerrainFromTheArguments()
    {
        Assert.AreEqual(TestTerrain.Flat, GameOptions.Parse([]).Terrain);
        Assert.AreEqual(TestTerrain.TestSlope, GameOptions.Parse(["--terrain=test-slope"]).Terrain);
        Assert.AreEqual(TestTerrain.TestPit, GameOptions.Parse(["--verbose", "--terrain=test-slope", "--terrain=test-pit"]).Terrain, "The last one wins.");
        Assert.AreEqual(TestTerrain.TestSlope, GameOptions.Parse(["--terrain=test-slope", "--terrain=mountains"]).Terrain, "Unknown values are ignored.");
        Assert.AreEqual(TestTerrain.Flat, GameOptions.Parse(["terrain=test-pit", "--terrain"]).Terrain);
        Assert.ThrowsExactly<ArgumentNullException>(() => GameOptions.Parse(null!));
    }

    [TestMethod]
    public void Slope_AndPit_AreFunctionsOfPositionOnly()
    {
        Assert.AreEqual(TestTerrains.Slope(10, 3), TestTerrains.Slope(10, -20));
        Assert.AreEqual(0f, TestTerrains.Slope(-5, 0));
        Assert.AreEqual(TestTerrains.Pit(12 + 4, 0), TestTerrains.Pit(12, -4));
        Assert.AreEqual(new Vector2(12, 0), TestTerrains.PitCenter);
    }
}
