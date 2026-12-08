namespace Bagger.E2E;

[TestClass]
public sealed class DiggingTests : BrowserTest
{
    private const double BucketCapacity = 0.7;      // BuiltInParts.Bucket, in m³
    private const double VolumeTolerance = 1e-6;    // m³; soil + tool volume is conserved up to rounding
    private static readonly int[] Grass = [92, 126, 55, 255]; // the untouched flat soil (see RenderingTests)

    // A grid below the cab (cab view), where the bucket digs when the boom is lowered and the bucket curled. Where the
    // hole shows exactly depends a little on how long the keys were held.
    private static readonly (double X, double Y)[] DugArea =
        [.. from x in new[] { 0.5, 0.53, 0.56, 0.59 } from y in new[] { 0.85, 0.88, 0.91, 0.94 } select (x, y)];

    [TestMethod]
    public async Task LoweringCurlingAndRaising_FillsTheBucketFromTheSoil()
    {
        await OpenGameAsync();
        var start = await GetStateAsync();
        Assert.AreEqual(0.0, start.ToolFill);
        Assert.AreEqual(BucketCapacity, start.ToolCapacity!.Value, 1e-6);

        var full = await DigAsync();

        Assert.IsGreaterThan(0.6, full.ToolFill!.Value, "The bucket is (nearly) full.");
        Assert.IsLessThan(start.SoilVolume!.Value - 0.6, full.SoilVolume!.Value, "The soil lost what the bucket holds.");
        Assert.AreEqual(start.SoilVolume.Value, full.SoilVolume.Value + full.ToolFill.Value, VolumeTolerance);
        Assert.IsFalse(full.IsCutting, "Raising the bucket out of the soil does not cut.");

        await Page.Keyboard.PressAsync("KeyT");
        var after = await WaitForStateAsync(s => s.Tick > full.Tick + 10);
        Assert.AreEqual("bucket", after.Excavator!.Tool, "The tool cannot be changed while it holds soil.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task SwingingAndDumping_EmptiesTheBucketAndRestoresTheSoilVolume()
    {
        await OpenGameAsync();
        var start = await GetStateAsync();
        await DigAsync();

        await HoldAsync("KeyQ", s => s.Excavator!.Joints.Swing > 1.4f);
        var swung = await GetStateAsync();
        Assert.IsGreaterThan(0.6, swung.ToolFill!.Value, "A curled bucket holds its soil while it swings.");
        await HoldAsync("KeyO", s => s.ToolFill == 0);

        var dumped = await GetStateAsync();
        Assert.AreEqual(start.SoilVolume!.Value, dumped.SoilVolume!.Value, VolumeTolerance, "The soil is back, as a pile.");
        var settled = await WaitForStateAsync(s => s.Tick > dumped.Tick + 30 && s.ChunksRebuiltLastFrame == 0, timeoutMs: 20_000);
        Assert.AreEqual(start.SoilVolume.Value, settled.SoilVolume!.Value, VolumeTolerance, "Settling the pile keeps the volume.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task DugArea_ChangesFromGrassToTheExcavatedSoilColor()
    {
        await OpenGameAsync();
        await Page.Keyboard.PressAsync("KeyC");
        await WaitForStateAsync(s => s.CameraMode == "Cab");
        foreach (var pixel in await ReadPixelsAsync(DugArea))
        {
            AssertColor(Grass, pixel, 3, "Untouched soil below the cab");
        }

        var full = await DigAsync();
        await WaitForStateAsync(s => s.Tick > full.Tick + 30 && s.ChunksRebuiltLastFrame == 0, timeoutMs: 20_000);

        // Exposed soil is brown (SoilColors.Soil, 0.55 / 0.41 / 0.26): more red than green, unlike grass, and with
        // more blue than the yellow machine. The hole's middle is the brownest point.
        var dug = (await ReadPixelsAsync(DugArea)).MaxBy(pixel => pixel[0] - pixel[1])!;
        Assert.IsGreaterThan(dug[1] + 10, dug[0], $"Red over green: [{string.Join(", ", dug)}]");
        Assert.IsGreaterThan(dug[2], dug[1], $"Green over blue: [{string.Join(", ", dug)}]");
        Assert.IsGreaterThan(0.35 * dug[0], dug[2], $"Not the yellow machine: [{string.Join(", ", dug)}]");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    // The dig cycle with keys: lower the boom (K) into the soil, curl the bucket (U) until it is full, raise it (I).
    private async Task<EngineState> DigAsync()
    {
        await HoldAsync("KeyK", s => s.Excavator!.Joints.Boom < -0.25f);
        await HoldAsync("KeyU", s => s.ToolFill > 0.6);
        await HoldAsync("KeyI", s => s.Excavator!.Joints.Boom > 0.3f);
        return await WaitForStateAsync(s => s.HeldKeys.Count == 0);
    }

    private async Task HoldAsync(string key, Func<EngineState, bool> until)
    {
        await Page.Keyboard.DownAsync(key);
        await WaitForStateAsync(until, timeoutMs: 20_000);
        await Page.Keyboard.UpAsync(key);
    }
}
