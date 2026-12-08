using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed class SoilTests : BrowserTest
{
    private const double FlatVolume = 64.0 * 64 * 4; // 64 m × 64 m down to the floor at −4 m
    private const float SlopePitch = 0.1974f;        // atan(0.2), TestTerrains.SlopeGrade

    [TestMethod]
    public async Task DefaultLevel_IsFlatSoilThatRebuildsNoChunkWhileUnchanged()
    {
        await OpenGameAsync();

        var start = await WaitForStateAsync(s => s.Frame > 2);
        await WaitForStateAsync(s => s.Frame > start.Frame + 10);
        var state = await GetStateAsync();

        Assert.AreEqual(0, state.ChunksRebuiltLastFrame);
        Assert.AreEqual("flat", state.Level);
        Assert.AreEqual(FlatVolume, state.SoilVolume!.Value, 1e-6);
        Assert.AreEqual(0f, state.Excavator!.Pitch);
        Assert.AreEqual(0f, state.Excavator.Roll);
        Assert.IsGreaterThan(64, state.DrawCalls, "64 soil chunks plus the excavator.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task LevelMenu_ListsTheLevelsAndLoadsTheChosenOne()
    {
        await OpenGameAsync();
        await Page.Keyboard.DownAsync("KeyW");
        await WaitForStateAsync(s => s.Excavator!.Position.X > 1);
        await Page.Keyboard.UpAsync("KeyW");
        await Page.Keyboard.PressAsync("Escape");
        await Page.GetByTestId("item-pause-levels").ClickAsync();

        var menu = await WaitForStateAsync(s => s.Screens.Count == 2 && s.Screens[1] == "levels");
        Assert.AreEqual("flat", menu.FocusedItem, "The loaded level is focused.");
        foreach (var level in new[] { "flat", "test-slope", "test-pit", "back" })
        {
            await Assertions.Expect(Page.GetByTestId($"item-levels-{level}")).ToBeVisibleAsync();
        }

        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync("Enter");

        var state = await WaitForStateAsync(s => s.GameState == "Playing" && s.Level == "test-slope");
        Assert.IsEmpty(state.Screens);
        Assert.AreEqual(new PointState(0, 0, 0), state.Excavator!.Position, "Respawned at the spawn point.");
        Assert.AreEqual(2, state.Excavator.SpawnCount);
        await WaitForStateAsync(s => s.Frame > state.Frame + 2 && s.ChunksRebuiltLastFrame == 0);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task SlopeLevel_PitchesTheExcavatorUpAfterDrivingOntoTheSlope()
    {
        await OpenGameAsync();
        var start = await LoadLevelAsync("test-slope");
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
    public async Task PitLevel_PitchesTheExcavatorDownIntoThePit()
    {
        await OpenGameAsync();
        Assert.IsLessThan(FlatVolume, (await LoadLevelAsync("test-pit")).SoilVolume!.Value, "The pit is dug out.");

        await Page.Keyboard.DownAsync("KeyW");

        var descending = await WaitForStateAsync(s => s.Excavator!.Pitch < -0.1f, timeoutMs: 20_000);
        Assert.IsLessThan(0f, descending.Excavator!.Position.Y);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
