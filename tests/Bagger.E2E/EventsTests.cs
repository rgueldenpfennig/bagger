namespace Bagger.E2E;

[TestClass]
public sealed class EventsTests : BrowserTest
{
    private static bool HasEventSince(EngineState state, string type, long tick) =>
        state.RecentEvents.Any(e => e.Type == type && e.Tick >= tick);

    [TestMethod]
    public async Task StartingFreePlay_RecordsTheFirstMachineAndTheStateChanges()
    {
        await OpenGameAsync();

        var state = await WaitForStateAsync(s => s.Tick > 0 && s.RecentEvents.Count(e => e.Type == "GameStateChanged") >= 2);

        Assert.AreEqual(new EventState(0, "MachineSpawned"), state.RecentEvents[0], "The first machine spawns before the main menu.");
        Assert.IsLessThanOrEqualTo(32, state.RecentEvents.Count);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task RespawningInTheGarage_RecordsMachineSpawned()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("KeyM");
        var before = await WaitForStateAsync(s => s.MenuOpen && s.Tick > 0);
        Assert.IsFalse(HasEventSince(before, "MachineSpawned", before.Tick));

        await Page.GetByTestId("item-garage-respawn").ClickAsync();

        var state = await WaitForStateAsync(s => HasEventSince(s, "MachineSpawned", before.Tick));
        Assert.AreEqual(2, state.Excavator?.SpawnCount);
    }

    [TestMethod]
    public async Task KeyT_RecordsToolChanged()
    {
        await OpenGameAsync();
        var before = await GetStateAsync();
        Assert.IsFalse(HasEventSince(before, "ToolChanged", 0));

        await Page.Keyboard.PressAsync("KeyT");

        var state = await WaitForStateAsync(s => HasEventSince(s, "ToolChanged", before.Tick));
        Assert.AreEqual("ditch-bucket", state.Excavator?.Tool);
    }

    [TestMethod]
    public async Task HoldingKeyI_RecordsJointLimitReached()
    {
        await OpenGameAsync();
        var before = await GetStateAsync();

        await Page.Keyboard.DownAsync("KeyI");

        await WaitForStateAsync(s => HasEventSince(s, "JointLimitReached", before.Tick));
    }
}
