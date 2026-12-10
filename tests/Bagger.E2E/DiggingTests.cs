using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.E2E;

[TestClass]
public sealed class DiggingTests : BrowserTest
{
    private const double BucketCapacity = 0.7;      // BuiltInParts.Bucket, in m³
    private const double VolumeTolerance = 1e-6;    // m³; soil + tool volume is conserved up to rounding
    private const double MaxPushDepth = 0.1;        // DigTuning.MaxPushDepth, in m
    private const int HoleRadius = 2;               // pixels sampled around the hole's middle, in hundredths of the canvas
    private static readonly int[] Grass = PixelPrediction.Lit(SoilColors.Grass, Vector3.UnitY); // the untouched flat soil

    // The canvas in front of the cab (cab view), in hundredths, where the bucket digs in DigAsync; the bucket hangs there
    // at spawn, so the boom is raised before the untouched soil is read. Where the hole lands depends on how far each
    // held key overshoots: when CI renders slowly, a frame runs up to 15 ticks (FixedTimestep's 0.25 s cap), and one
    // more frame of KeyL moves the hole by several hundredths. So the area is wide, and the test finds the hole in it
    // from where the bucket filled.
    private static readonly (int X, int Y)[] DigArea = [.. from x in Enumerable.Range(46, 19) from y in Enumerable.Range(48, 27) select (x, y)];

    [TestMethod]
    public async Task LoweringCurlingAndRaising_FillsTheBucketFromTheSoil()
    {
        await OpenGameAsync();
        var start = await GetStateAsync();
        Assert.AreEqual(0.0, start.ToolFill);
        Assert.AreEqual(BucketCapacity, start.ToolCapacity!.Value, 1e-6);

        var (_, full) = await DigAsync();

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
    public async Task HoldingLowerBoom_StopsTheBucketOnTheSoilWithoutDigging()
    {
        await OpenGameAsync();
        var start = await GetStateAsync();
        Assert.AreEqual(0.0, start.ToolDepth!.Value, "The bucket starts above the soil.");

        var deepest = 0.0;
        await Page.Keyboard.DownAsync("KeyK");
        var held = await WaitForStateAsync(
            s =>
            {
                deepest = Math.Max(deepest, s.ToolDepth!.Value);
                return s.Tick >= start.Tick + 180;
            },
            timeoutMs: 20_000);
        await Page.Keyboard.UpAsync("KeyK");

        Assert.IsLessThanOrEqualTo(MaxPushDepth + 0.01, deepest, "The back of the bucket is not pushed into the soil.");
        Assert.IsGreaterThan(MaxPushDepth - 0.01, held.ToolDepth!.Value, "It rests on the soil.");
        Assert.AreEqual(0.0, held.ToolFill);
        Assert.AreEqual(start.SoilVolume!.Value, held.SoilVolume!.Value, "No soil was removed.");
        Assert.IsGreaterThan(-0.7f, held.Excavator!.Joints.Boom, "The boom stopped above its lower limit (−45°).");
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
        await HoldAsync("KeyI", s => s.Excavator!.Joints.Boom > 0.9f);
        var raised = await GetStateAsync();
        await WaitForStateAsync(s => s.Tick > raised.Tick + 30);
        var untouched = DigArea.Zip(await ReadPixelsAsync([.. DigArea.Select(ToCanvas)])).ToDictionary();

        var (filled, full) = await DigAsync();
        var settled = await WaitForStateAsync(s => s.Tick > full.Tick + 30 && s.ChunksRebuiltLastFrame == 0, timeoutMs: 20_000);

        // When the bucket filled, its tip was in the hole; the hole shows on the canvas around that point of the flat
        // level's untouched surface (y = 0).
        var tip = filled.Excavator!.ToolTip;
        var reference = ShadowReference.From(settled);
        var middle = new Vector3(tip.X, 0, tip.Z);
        var (x, y) = reference.ToScreen(middle);
        (int X, int Y)[] hole =
        [
            .. from dx in Enumerable.Range(-HoleRadius, (2 * HoleRadius) + 1)
               from dy in Enumerable.Range(-HoleRadius, (2 * HoleRadius) + 1)
               select ((int)Math.Round(x * 100) + dx, (int)Math.Round(y * 100) + dy),
        ];
        foreach (var point in hole)
        {
            Assert.IsTrue(untouched.TryGetValue(point, out var before), $"The hole at ({x:0.000}, {y:0.000}) lies outside the area read before digging.");
            AssertColor(Grass, before, 3, $"Untouched soil at {point} before digging");
        }

        // Exposed soil is brown (SoilColors.Soil, sRGB 0.55 / 0.41 / 0.26): more red than green, unlike grass, and with
        // more blue than the yellow machine. The hole's middle is the brownest point.
        var dug = (await ReadPixelsAsync([.. hole.Select(ToCanvas)])).MaxBy(pixel => pixel[0] - pixel[1])!;
        Assert.IsGreaterThan(dug[1] + 10, dug[0], $"Red over green at ({x:0.000}, {y:0.000}): [{string.Join(", ", dug)}]");
        Assert.IsGreaterThan(dug[2], dug[1], $"Green over blue at ({x:0.000}, {y:0.000}): [{string.Join(", ", dug)}]");
        Assert.IsGreaterThan(0.35 * dug[0], dug[2], $"Not the yellow machine at ({x:0.000}, {y:0.000}): [{string.Join(", ", dug)}]");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    // A realistic dig cycle with keys: stick out (L), lower the boom (K) until the bucket touches the soil (its back
    // rests on it, its opening faces the machine), pull the stick in (J) so the bucket cuts through the soil until it
    // is full, then raise the boom (I) while curling the bucket (U), so it keeps its soil. The bucket is not opened
    // further (O): opened wide, it fills deep in one stroke and pours its soil out while it comes up, and in headless
    // Chromium a held key overshoots too far to open it just a little. Returns the first state seen with the bucket
    // (nearly) full, and the state once the bucket is raised.
    private async Task<(EngineState Filled, EngineState Full)> DigAsync()
    {
        await HoldAsync("KeyL", s => s.Excavator!.Joints.Stick > -1.3f);
        await HoldAsync("KeyK", s => s.ToolDepth > 0);
        var filled = await HoldAsync("KeyJ", s => s.ToolFill > 0.6);
        await HoldAsync(["KeyI", "KeyU"], s => s.Excavator!.Joints.Boom > 0.3f);
        return (filled, await WaitForStateAsync(s => s.HeldKeys.Count == 0));
    }

    private Task<EngineState> HoldAsync(string key, Func<EngineState, bool> until) => HoldAsync([key], until);

    // Holds the keys until a state meets the condition and returns that state.
    private async Task<EngineState> HoldAsync(string[] keys, Func<EngineState, bool> until)
    {
        foreach (var key in keys)
        {
            await Page.Keyboard.DownAsync(key);
        }

        var state = await WaitForStateAsync(until, timeoutMs: 20_000);
        foreach (var key in keys)
        {
            await Page.Keyboard.UpAsync(key);
        }

        return state;
    }

    private static (double X, double Y) ToCanvas((int X, int Y) point) => (point.X / 100.0, point.Y / 100.0);
}
