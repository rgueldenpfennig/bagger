using System.Text.Json;
using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// Base class for browser tests: fresh context + page per test, collects console errors, saves a
/// screenshot on failure, and offers helpers for the game's <c>window.bagger</c> test hook.
/// </summary>
public abstract class BrowserTest
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private IBrowserContext? _context;

    public TestContext TestContext { get; set; } = null!;

    protected IPage Page { get; private set; } = null!;

    /// <summary>Console errors, uncaught exceptions and failed HTTP responses raised by the page.</summary>
    protected List<string> PageErrors { get; } = [];

    /// <summary>Viewport used for new pages; override to test other sizes.</summary>
    protected virtual ViewportSize Viewport => new() { Width = 1280, Height = 720 };

    /// <summary>Whether new pages emulate a touch screen (needed for <c>TapAsync</c>).</summary>
    protected virtual bool HasTouch => false;

    /// <summary>Whether new pages emulate a mobile browser (meta viewport, touch as the primary pointer).</summary>
    protected virtual bool IsMobile => false;

    /// <summary>The emulated <c>devicePixelRatio</c>; null for the browser's default.</summary>
    protected virtual float? DeviceScaleFactor => null;

    /// <summary>Browser locale (<c>navigator.languages</c>) for new pages; picks the default language and units.</summary>
    protected virtual string Locale => "en-US";

    [TestInitialize]
    public async Task OpenPageAsync()
    {
        _context = await E2EEnvironment.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = E2EEnvironment.BaseUrl.ToString(),
            ViewportSize = Viewport,
            Locale = Locale,
            HasTouch = HasTouch,
            IsMobile = IsMobile,
            DeviceScaleFactor = DeviceScaleFactor,
        });
        Page = await _context.NewPageAsync();
        Page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                PageErrors.Add($"console.error: {message.Text}");
            }
        };
        Page.PageError += (_, error) => PageErrors.Add($"pageerror: {error}");
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                PageErrors.Add($"HTTP {response.Status}: {response.Url}");
            }
        };
    }

    [TestCleanup]
    public async Task ClosePageAsync()
    {
        if (TestContext.CurrentTestOutcome != UnitTestOutcome.Passed && Page is not null)
        {
            var path = Path.Combine(TestContext.TestResultsDirectory ?? Path.GetTempPath(), $"{TestContext.TestName}.png");
            await Page.ScreenshotAsync(new PageScreenshotOptions { Path = path });
            TestContext.AddResultFile(path);
        }

        if (_context is not null)
        {
            await _context.DisposeAsync();
        }
    }

    /// <summary>Opens the app and waits until the .NET runtime has started and shows the main menu.</summary>
    protected async Task OpenMainMenuAsync()
    {
        await Page.GotoAsync("./");
        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });
    }

    /// <summary>Opens the app and starts free play from the main menu, so the simulation is running.</summary>
    protected async Task OpenGameAsync()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-free-play").ClickAsync();
        await WaitForStateAsync(s => s.GameState == "Playing");
    }

    /// <summary>
    /// While playing, loads the level <paramref name="level"/> (e.g. <c>"test-slope"</c>) through the pause menu, the
    /// way a player does, and waits until it is playing again.
    /// </summary>
    protected async Task<EngineState> LoadLevelAsync(string level)
    {
        await Page.Keyboard.PressAsync("Escape");
        await Page.GetByTestId("item-pause-levels").ClickAsync();
        await Page.GetByTestId($"item-levels-{level}").ClickAsync();
        return await WaitForStateAsync(s => s.GameState == "Playing" && s.Level == level);
    }

    // The state once the excavator and the camera have stopped moving (the camera eases toward its target): unchanged
    // over 10 simulation steps. Steps are counted, not wall time, because a busy browser can skip frames.
    protected async Task<EngineState> SettledStateAsync()
    {
        var previous = await WaitForStateAsync(s => s.Frame > 2 && s.Camera is not null);
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var state = await WaitForStateAsync(s => s.Tick >= previous.Tick + 10, timeoutMs: 20_000);
            if (IsSameScene(previous, state))
            {
                return state;
            }

            previous = state;
        }

        throw new TimeoutException($"The scene did not settle. Last state: {previous}");
    }

    // Fails if the scene moved after the reference was taken, so a pixel mismatch is not blamed on the rendering.
    protected async Task AssertUnchangedAsync(EngineState settled)
    {
        var now = await GetStateAsync();
        Assert.IsTrue(IsSameScene(settled, now), $"The scene moved while the pixels were read: {settled} → {now}");
    }

    protected static bool IsSameScene(EngineState a, EngineState b) =>
        Distance(a.Camera!.Position, b.Camera!.Position) < 1e-3
        && Distance(a.Camera.Target, b.Camera.Target) < 1e-3
        && a.Excavator! == b.Excavator!;

    private static double Distance(PointState a, PointState b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));

    /// <summary>Reads the engine state via <c>window.bagger.getState()</c>.</summary>
    protected async Task<EngineState> GetStateAsync()
    {
        var json = await Page.EvaluateAsync<string>("() => JSON.stringify(window.bagger.getState())");
        return JsonSerializer.Deserialize<EngineState>(json, JsonOptions)
            ?? throw new InvalidOperationException("window.bagger.getState() returned null.");
    }

    /// <summary>
    /// Reads RGBA pixels of the canvas inside the next animation frame, after the game has rendered it.
    /// Coordinates are fractions (0..1) of the drawing buffer, measured from the top-left corner.
    /// </summary>
    protected async Task<int[][]> ReadPixelsAsync(params (double X, double Y)[] points)
    {
        ArgumentNullException.ThrowIfNull(points);
        double[][] coordinates = [.. points.Select(p => new[] { p.X, p.Y })];
        return await Page.EvaluateAsync<int[][]>("""
            points => new Promise(resolve => requestAnimationFrame(() => {
              const gl = document.querySelector('[data-testid=game-canvas]').getContext('webgl2');
              const w = gl.drawingBufferWidth, h = gl.drawingBufferHeight;
              resolve(points.map(([fx, fy]) => {
                const px = new Uint8Array(4);
                const x = Math.min(w - 1, Math.floor(fx * w));
                const y = Math.min(h - 1, Math.floor((1 - fy) * h)); // GL rows start at the bottom
                gl.readPixels(x, y, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, px);
                return Array.from(px);
              }));
            }))
            """, coordinates);
    }

    /// <summary>Asserts that each channel of <paramref name="actual"/> is within ± <paramref name="tolerance"/> of <paramref name="expected"/>.</summary>
    protected static void AssertColor(int[] expected, int[] actual, int tolerance, string what)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.IsLessThanOrEqualTo(
                tolerance,
                Math.Abs(expected[i] - actual[i]),
                $"{what}: expected ~[{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
        }
    }

    /// <summary>Polls the engine state until <paramref name="predicate"/> holds (no fixed sleeps).</summary>
    protected async Task<EngineState> WaitForStateAsync(Func<EngineState, bool> predicate, int timeoutMs = 10_000)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            var state = await GetStateAsync();
            if (predicate(state))
            {
                return state;
            }

            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Engine state condition not met within {timeoutMs} ms. Last state: {state}");
            }

            await Page.WaitForTimeoutAsync(50);
        }
    }
}

/// <summary>Mirror of Bagger.Core.Diagnostics.EngineSnapshot as seen through the JS hook.</summary>
public sealed record EngineState(
    long Tick,
    long Frame,
    int Width,
    int Height,
    IReadOnlyList<string> HeldKeys,
    int DrawCalls,
    int Triangles,
    string GameState,
    IReadOnlyList<string> Screens,
    string? FocusedItem,
    bool ShowFrameRate,
    double FramesPerSecond,
    string Language,
    string UnitSystem,
    bool MenuOpen,
    ExcavatorState? Excavator,
    string? CameraMode,
    string Version,
    IReadOnlyList<EventState> RecentEvents,
    string? Level,
    double? SoilVolume,
    int ChunksRebuiltLastFrame,
    bool KeyHelpVisible,
    AudioStateSnapshot Audio,
    double? ToolFill,
    double? ToolCapacity,
    double? ToolDepth,
    bool IsCutting,
    string ActiveInputDevice,
    bool GamepadConnected,
    string GamepadStyle,
    bool TouchControlsVisible,
    string TouchMode,
    double PixelRatio,
    CameraState? Camera,
    ShadowState? Shadow,
    DisplayState Display)
{
    public override string ToString() =>
        $"tick={Tick} frame={Frame} size={Width}x{Height} keys=[{string.Join(',', HeldKeys)}] drawCalls={DrawCalls} triangles={Triangles} " +
        $"state={GameState} screens=[{string.Join(',', Screens)}] focused={FocusedItem} " +
        $"showFps={ShowFrameRate} fps={FramesPerSecond:0.#} language={Language} units={UnitSystem} menuOpen={MenuOpen} excavator={Excavator} camera={CameraMode} version={Version} level={Level} soil={SoilVolume} toolFill={ToolFill} toolCapacity={ToolCapacity} toolDepth={ToolDepth} cutting={IsCutting} chunksRebuilt={ChunksRebuiltLastFrame} " +
        $"audio={Audio.State}/{Audio.OneShotsPlayed}/{Audio.OutputLevel:0.####} volume={Audio.MasterVolume}/{Audio.EffectsVolume}/{(Audio.Muted ? "muted" : "on")}/{Audio.MasterGain:0.####} " +
        $"voices=[{string.Join(',', Audio.Voices.Select(v => $"{v.Id}:{v.Gain:0.###}@{v.Rate:0.###}"))}] engineLoad={Audio.EngineLoad:0.###} " +
        $"events=[{string.Join(',', RecentEvents.Select(e => $"{e.Type}@{e.Tick}"))}] keyHelp={KeyHelpVisible} device={ActiveInputDevice} gamepad={GamepadConnected}/{GamepadStyle} " +
        $"touch={TouchControlsVisible}/{TouchMode} pixelRatio={PixelRatio} fullscreen={Display.Fullscreen} (supported: {Display.FullscreenSupported})";
}

/// <summary>Mirror of Bagger.Core.Diagnostics.ExcavatorSnapshot.</summary>
public sealed record ExcavatorState(
    string Undercarriage,
    string Tool,
    PointState Position,
    float Heading,
    JointsState Joints,
    PointState ToolTip,
    int SpawnCount,
    float Speed,
    PointState Velocity,
    float Pitch,
    float Roll);

/// <summary>Mirror of Bagger.Core.Diagnostics.CameraSnapshot.</summary>
public sealed record CameraState(PointState Position, PointState Target, float FieldOfViewY, float NearPlane, float FarPlane);

/// <summary>Mirror of Bagger.Core.Diagnostics.ShadowSnapshot.</summary>
public sealed record ShadowState(int Resolution, float Size);

/// <summary>Mirror of Bagger.Core.Diagnostics.DisplaySnapshot.</summary>
public sealed record DisplayState(bool FullscreenSupported, bool Fullscreen);

/// <summary>Mirror of Bagger.Core.Diagnostics.AudioSnapshot.</summary>
public sealed record AudioStateSnapshot(
    string State,
    long OneShotsPlayed,
    double OutputLevel,
    int MasterVolume,
    int EffectsVolume,
    bool Muted,
    double MasterGain,
    IReadOnlyList<VoiceState> Voices,
    double EngineLoad)
{
    /// <summary>The looped voice <paramref name="id"/> of the last frame, or null when it is silent.</summary>
    public VoiceState? Voice(string id) => Voices.FirstOrDefault(voice => voice.Id == id);
}

/// <summary>Mirror of Bagger.Core.Diagnostics.VoiceSnapshot.</summary>
public sealed record VoiceState(string Id, double Gain, double Rate);

/// <summary>Mirror of Bagger.Core.Simulation.EventRecord: a delivered game event.</summary>
public sealed record EventState(long Tick, string Type);

/// <summary>Mirror of Bagger.Core.Diagnostics.Point3.</summary>
public sealed record PointState(float X, float Y, float Z);

/// <summary>Mirror of Bagger.Core.Excavators.JointAngles (radians).</summary>
public sealed record JointsState(float Swing, float Boom, float Stick, float Tool);
