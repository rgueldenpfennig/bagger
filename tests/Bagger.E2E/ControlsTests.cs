namespace Bagger.E2E;

[TestClass]
public sealed class ControlsTests : BrowserTest
{
    private const float BoomMaxAngle = 60 * MathF.PI / 180; // BuiltInParts.House.BoomJoint

    private static float Distance(PointState a, PointState b) =>
        MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    [TestMethod]
    public async Task HoldingKeyW_IncreasesTheDistanceTravelled()
    {
        await OpenGameAsync();
        var start = (await GetStateAsync()).Excavator!.Position;

        await Page.Keyboard.DownAsync("KeyW");

        var moving = await WaitForStateAsync(s => Distance(start, s.Excavator!.Position) > 0.5f);
        Assert.IsGreaterThan(0f, moving.Excavator!.Speed);
        Assert.IsGreaterThan(0f, moving.Excavator.Velocity.X, "Driving forward along +X.");
        var further = await WaitForStateAsync(s => Distance(start, s.Excavator!.Position) > Distance(start, moving.Excavator.Position) + 1);
        Assert.IsLessThanOrEqualTo(3.001f, further.Excavator!.Speed, "Tracks top out at 3 m/s.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyQ_ChangesTheSwingAngle()
    {
        await OpenGameAsync();

        await Page.Keyboard.DownAsync("KeyQ");

        await WaitForStateAsync(s => s.Excavator!.Joints.Swing > 0.3f);
        await Page.Keyboard.UpAsync("KeyQ");
        var stopped = await WaitForStateAsync(s => s.HeldKeys.Count == 0);
        Assert.AreEqual(new PointState(0, 0, 0), stopped.Excavator!.Position, "Swinging does not move the undercarriage.");
    }

    [TestMethod]
    public async Task KeyI_RaisesTheBoomAndStopsAtTheLimit()
    {
        await OpenGameAsync();
        var start = (await GetStateAsync()).Excavator!.Joints.Boom;

        await Page.Keyboard.DownAsync("KeyI");

        await WaitForStateAsync(s => s.Excavator!.Joints.Boom > start + 0.1f);
        var atLimit = await WaitForStateAsync(s => s.Excavator!.Joints.Boom >= BoomMaxAngle - 1e-5f);
        await WaitForStateAsync(s => s.Tick > atLimit.Tick + 10);
        var later = await GetStateAsync();
        Assert.AreEqual(BoomMaxAngle, later.Excavator!.Joints.Boom, 1e-5f, "The boom stays at its limit while KeyI is held.");
        Assert.Contains("KeyI", later.HeldKeys);
    }

    [TestMethod]
    public async Task KeyT_ChangesTheTool()
    {
        await OpenGameAsync();

        await Page.Keyboard.PressAsync("KeyT");

        var state = await WaitForStateAsync(s => s.Excavator!.Tool == "ditch-bucket");
        Assert.AreEqual(1, state.Excavator!.SpawnCount, "Changing the tool does not respawn.");

        await Page.Keyboard.PressAsync("KeyT");
        await WaitForStateAsync(s => s.Excavator!.Tool == "bucket");
    }

    [TestMethod]
    public async Task KeyC_ChangesTheCameraMode()
    {
        await OpenGameAsync();
        Assert.AreEqual("Chase", (await GetStateAsync()).CameraMode);

        await Page.Keyboard.PressAsync("KeyC");
        await WaitForStateAsync(s => s.CameraMode == "Cab");

        await Page.Keyboard.PressAsync("KeyC");
        await WaitForStateAsync(s => s.CameraMode == "Chase");
    }

    [TestMethod]
    public async Task Driving_ChangesThePicture_BecauseTheCameraFollows()
    {
        // Flat soil looks the same everywhere: the pit ahead gives the picture something that moves.
        await OpenGameAsync();
        await LoadLevelAsync("test-pit");
        (double X, double Y)[] ground = [.. from x in new[] { 0.05, 0.2, 0.3, 0.4, 0.8, 0.95 } from y in new[] { 0.35, 0.45, 0.55, 0.7, 0.82, 0.95 } select (x, y)];
        var before = await ReadPixelsAsync(ground);

        await Page.Keyboard.DownAsync("KeyW");
        await WaitForStateAsync(s => s.Excavator!.Position.X > 3.3f);
        await Page.Keyboard.UpAsync("KeyW");
        await WaitForStateAsync(s => s.Excavator!.Speed == 0);

        var after = await ReadPixelsAsync(ground);
        var changed = before.Zip(after).Count(pair => pair.First.Zip(pair.Second).Any(channel => Math.Abs(channel.First - channel.Second) > 3));
        Assert.IsGreaterThan(0, changed, "The ground under the camera moved.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
