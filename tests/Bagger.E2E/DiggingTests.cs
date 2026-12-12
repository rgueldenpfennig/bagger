using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.E2E;

/// <summary>
/// The dig cycle in the browser. A realistic dig lowers the opened bucket until its teeth are a little way in the soil;
/// in headless Chromium the game runs at a few frames per second, so a held key moves a joint many ticks past where it
/// should stop and plunges the bucket into a cut deep enough to stall the arm. The digs therefore use the scripted
/// gamepad's analog sticks (see <see cref="GamepadTestBase"/>) at a fraction of full speed.
/// </summary>
[TestClass]
public sealed class DiggingTests : GamepadTestBase
{
    private const double BucketCapacity = 0.7;      // BuiltInParts.Bucket, in m³
    private const double VolumeTolerance = 1e-6;    // m³; soil + tool volume is conserved up to rounding
    private const double MaxPushDepth = 0.1;        // DigTuning.MaxPushDepth, in m
    private const double MinStrokeFill = 0.25;      // m³; one stroke of DigAsync takes 0.3–0.7 m³, more if it starts deeper
    private const int DigTimeoutMs = 60_000;        // a stroke that starts deep is slowed by the soil for several seconds
    private const int HoleRadius = 2;               // pixels sampled around the hole's middle, in hundredths of the canvas
    private static readonly int[] Grass = PixelPrediction.Lit(SoilColors.Grass, Vector3.UnitY); // the untouched flat soil

    // The canvas in front of the cab (cab view), in hundredths, where the bucket digs in DigAsync; the bucket hangs there
    // at spawn, so the boom is raised before the untouched soil is read. Where the hole lands depends on how far each
    // input overshoots: when CI renders slowly, a frame runs up to 15 ticks (FixedTimestep's 0.25 s cap), and one more
    // frame of the stick moves the hole by several hundredths. So the area is wide, and the test finds the hole in it
    // from where the bucket cut deepest.
    private static readonly (int X, int Y)[] DigArea = [.. from x in Enumerable.Range(46, 19) from y in Enumerable.Range(48, 27) select (x, y)];

    [TestMethod]
    public async Task LoweringCurlingAndRaising_FillsTheBucketFromTheSoil()
    {
        await OpenGameWithPadAsync();
        var start = await GetStateAsync();
        Assert.AreEqual(0.0, start.ToolFill);
        Assert.AreEqual(BucketCapacity, start.ToolCapacity!.Value, 1e-6);

        var (_, full) = await DigAsync();

        Assert.IsGreaterThan(MinStrokeFill, full.ToolFill!.Value, "One stroke fills a good part of the bucket.");
        Assert.IsLessThan(start.SoilVolume!.Value - MinStrokeFill, full.SoilVolume!.Value, "The soil lost what the bucket holds.");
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
        await OpenGameWithPadAsync();
        var start = await GetStateAsync();
        await DigAsync();

        await HoldAsync("KeyQ", s => s.Excavator!.Joints.Swing > 1.4f);
        var swung = await GetStateAsync();
        Assert.IsGreaterThan(MinStrokeFill, swung.ToolFill!.Value, "A curled bucket holds its soil while it swings.");

        // Dump from high up: a bucket that pours just above the soil buries its own tip in the pile and stops pouring.
        await HoldAsync("KeyI", s => s.Excavator!.Joints.Boom > 0.8f);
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
        await OpenGameWithPadAsync();
        await Page.Keyboard.PressAsync("KeyC");
        await WaitForStateAsync(s => s.CameraMode == "Cab");
        await HoldAsync("KeyI", s => s.Excavator!.Joints.Boom > 0.9f);
        var raised = await GetStateAsync();
        await WaitForStateAsync(s => s.Tick > raised.Tick + 30);
        var untouched = DigArea.Zip(await ReadPixelsAsync([.. DigArea.Select(ToCanvas)])).ToDictionary();

        var (cut, full) = await DigAsync();
        var settled = await WaitForStateAsync(s => s.Tick > full.Tick + 30 && s.ChunksRebuiltLastFrame == 0, timeoutMs: 20_000);

        // Where the bucket cut deepest, its tip was in the hole; the hole shows on the canvas around that point of the
        // flat level's untouched surface (y = 0).
        var tip = cut.Excavator!.ToolTip;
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

    [TestMethod]
    public async Task RealisticDig_SlowsTheArmWhileCutting_AndFillsTheBucketGradually()
    {
        await OpenGameWithPadAsync();
        var states = new List<EngineState>();

        await ApproachAsync();
        await HoldPadAsync(0, StickIn, Curl(0.5), 0, s =>
        {
            states.Add(s);
            return s.ToolFill > 0 && s.ToolDepth == 0;
        });

        var cutting = states.Where(s => s.IsCutting).ToList();
        Assert.IsNotEmpty(cutting, "The bucket cut.");
        Assert.IsTrue(cutting.Exists(s => s.DigResistance < 1), $"The soil slows the arm while it cuts: {string.Join(", ", cutting.Select(s => s.DigResistance))}");
        var full = states[^1].ToolFill!.Value;
        var first = states.First(s => s.ToolFill > 0);
        var filled = states.First(s => s.ToolFill >= full);
        Assert.IsGreaterThanOrEqualTo(30L, filled.Tick - first.Tick, $"The fill rose over ticks {first.Tick} to {filled.Tick}, not in one step.");
        Assert.IsTrue(states.Exists(s => s.ToolFill > 0 && s.ToolFill < 0.5 * full), "It passed through partial fills.");

        var after = await WaitForStateAsync(s => s.Tick > states[^1].Tick + 30);
        Assert.AreEqual(1.0, after.DigResistance, "Out of the soil, the arm is back at full speed.");
        Assert.IsFalse(after.IsCutting);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    // Stick axes of the scripted pad (standard mapping, ISO layout): left stick up pushes the stick out, down pulls it
    // in; right stick up lowers the boom, down raises it, left curls the bucket, right opens it. The pad's dead zone
    // (0.15) is rescaled, so Axis(f) moves a joint at the share f of its full speed.
    private const double StickOut = -1;
    private const double StickIn = 1;

    private static double Axis(double share) => 0.15 + (0.85 * share);

    private static double Curl(double share) => -Axis(share);

    // The approach of a realistic dig: the stick out, the bucket opened, the boom lowered slowly until the bucket is a
    // little way in the soil (its teeth lead, the opening faces forward and down).
    private async Task ApproachAsync()
    {
        await HoldPadAsync(0, StickOut, 0, 0, s => s.Excavator!.Joints.Stick > -1.3f);
        await HoldPadAsync(0, 0, Axis(0.3), 0, s => s.Excavator!.Joints.Tool > -0.8f);
        await HoldPadAsync(0, 0, 0, -Axis(0.1), s => s.ToolDepth > 0.15);
    }

    // A realistic dig cycle: the approach, then the stick pulls the bucket in while it curls, so it cuts through the
    // soil and fills gradually until it comes out again, then the boom raises it while it curls on, so it keeps its soil.
    // Returns the state seen with the bucket's tip deepest while it cut (in the hole), and the state once it is raised.
    private async Task<(EngineState Cut, EngineState Full)> DigAsync()
    {
        await ApproachAsync();
        EngineState? cut = null;
        await HoldPadAsync(0, StickIn, Curl(0.5), 0, s =>
        {
            cut = s.IsCutting && (cut is null || s.Excavator!.ToolTip.Y < cut.Excavator!.ToolTip.Y) ? s : cut;
            return s.ToolFill > 0 && s.ToolDepth == 0;
        });
        var full = await HoldPadAsync(0, 0, -1, 1, s => s.Excavator!.Joints.Boom > 0.3f);
        Assert.IsNotNull(cut, "The bucket cut.");
        return (cut, full);
    }

    // Holds the pad's sticks at the given axes until a state meets the condition, then centers them; returns that state.
    private async Task<EngineState> HoldPadAsync(double leftX, double leftY, double rightX, double rightY, Func<EngineState, bool> until)
    {
        await SetAxesAsync(leftX, leftY, rightX, rightY);
        var state = await WaitForStateAsync(until, DigTimeoutMs);
        await SetAxesAsync(0, 0);
        return state;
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
