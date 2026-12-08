namespace Bagger.E2E;

[TestClass]
public sealed class SoilTests : BrowserTest
{
    private const double FlatVolume = 64.0 * 64 * 4; // 64 m × 64 m down to the floor at −4 m
    private const float SlopePitch = 0.1974f;        // atan(0.2), TestTerrains.SlopeGrade

    [TestMethod]
    public async Task DefaultTerrain_IsFlatSoilThatRebuildsNoChunkWhileUnchanged()
    {
        await OpenGameAsync();

        var start = await WaitForStateAsync(s => s.Frame > 2);
        await WaitForStateAsync(s => s.Frame > start.Frame + 10);
        var state = await GetStateAsync();

        Assert.AreEqual(0, state.ChunksRebuiltLastFrame);
        Assert.AreEqual(FlatVolume, state.SoilVolume!.Value, 1e-6);
        Assert.AreEqual(0f, state.Excavator!.Pitch);
        Assert.AreEqual(0f, state.Excavator.Roll);
        Assert.IsGreaterThan(64, state.DrawCalls, "64 soil chunks plus the excavator.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task SlopeTerrain_PitchesTheExcavatorUpAfterDrivingOntoTheSlope()
    {
        await OpenGameAsync("./?arg=--terrain=test-slope");
        var start = await GetStateAsync();
        Assert.AreEqual(0f, start.Excavator!.Pitch, "The spawn point is flat.");
        Assert.IsGreaterThan(FlatVolume, start.SoilVolume!.Value, "The ramp and plateau add soil.");

        await Page.Keyboard.DownAsync("KeyW");

        var climbing = await WaitForStateAsync(s => s.Excavator!.Pitch > SlopePitch * 0.9f, timeoutMs: 20_000);
        Assert.IsGreaterThan(0f, climbing.Excavator!.Position.Y);
        Assert.AreEqual(0f, climbing.Excavator.Roll, 1e-4f);
        await Page.Keyboard.UpAsync("KeyW");
        Assert.AreEqual(0, (await GetStateAsync()).ChunksRebuiltLastFrame, "Driving does not change the soil.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task PitTerrain_PitchesTheExcavatorDownIntoThePit()
    {
        await OpenGameAsync("./?arg=--terrain=test-pit");
        Assert.IsLessThan(FlatVolume, (await GetStateAsync()).SoilVolume!.Value, "The pit is dug out.");

        await Page.Keyboard.DownAsync("KeyW");

        var descending = await WaitForStateAsync(s => s.Excavator!.Pitch < -0.1f, timeoutMs: 20_000);
        Assert.IsLessThan(0f, descending.Excavator!.Position.Y);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
