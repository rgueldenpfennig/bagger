using System.Diagnostics;

namespace Bagger.E2E;

[TestClass]
public sealed class AudioTests : BrowserTest
{
    // A spot of the page outside every menu item and button: a click there only counts as a user gesture.
    private async Task ClickEmptySpotAsync() => await Page.Mouse.ClickAsync(8, 8);

    private async Task UnlockAsync()
    {
        await OpenMainMenuAsync();
        await ClickEmptySpotAsync();
        await WaitForStateAsync(s => s.Audio.State == "Running");
    }

    // The level lasts only as long as a sound (a few frames), so the page samples it every frame, starting before
    // the key press; the returned task resolves with the highest level seen. window.levelTrace keeps every sample
    // (time:one-shots:level) for the failure message.
    private async Task<Func<Task<double>>> StartLevelProbeAsync(int frames)
    {
        await Page.EvaluateAsync("""
            frames => {
              window.levelProbe = new Promise(resolve => {
                let max = 0;
                window.levelTrace = [];
                const sample = (left) => {
                  const audio = window.bagger.getState().audio;
                  window.levelTrace.push(`${performance.now().toFixed(0)}:${audio.oneShotsPlayed}:${audio.outputLevel.toFixed(4)}`);
                  max = Math.max(max, audio.outputLevel);
                  if (left === 0 || max > 0) {
                    resolve(max);
                  } else {
                    requestAnimationFrame(() => sample(left - 1));
                  }
                };
                sample(frames);
              });
            }
            """, frames);
        return () => Page.EvaluateAsync<double>("() => window.levelProbe");
    }

    private async Task SetVisibilityAsync(string visibility) => await Page.EvaluateAsync("""
        visibility => {
          Object.defineProperty(document, 'visibilityState', { value: visibility, configurable: true });
          document.dispatchEvent(new Event('visibilitychange'));
        }
        """, visibility);

    [TestMethod]
    public async Task AfterLoad_AudioIsLockedAndSilent()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.Frame > 5);

        Assert.AreEqual(("Locked", 0L, 0.0), (state.Audio.State, state.Audio.OneShotsPlayed, state.Audio.OutputLevel));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Click_UnlocksAudio()
    {
        await OpenMainMenuAsync();

        await ClickEmptySpotAsync();

        var state = await WaitForStateAsync(s => s.Audio.State == "Running");
        Assert.AreEqual("MainMenu", state.GameState, "The click only unlocks audio.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    // Alone, because the measured level depends on frame timing: the analyser sees the last ~0.18 s of output, and
    // with eight busy pages frames can be half a second apart, so a 35 ms click falls between two frames.
    [TestMethod]
    [DoNotParallelize]
    public async Task Enter_InMainMenu_PlaysTheClick()
    {
        await UnlockAsync();
        await Page.Keyboard.PressAsync("ArrowDown"); // focuses the settings, silently
        var before = await WaitForStateAsync(s => s.FocusedItem == "settings");
        var maxLevel = await StartLevelProbeAsync(frames: 60);

        await Page.Keyboard.PressAsync("Enter");

        var state = await WaitForStateAsync(s => s.Audio.OneShotsPlayed == before.Audio.OneShotsPlayed + 1);
        CollectionAssert.AreEqual(new[] { "main-menu", "settings" }, state.Screens.ToArray());
        Assert.AreEqual(0, before.Audio.OneShotsPlayed, "Moving the focus is silent.");
        Assert.IsGreaterThan(0, await maxLevel(), "The click should reach the master output. " + await Page.EvaluateAsync<string>("() => window.levelTrace.join(' ')"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task ClickOnMenuItem_PlaysTheClick()
    {
        await UnlockAsync();
        var settings = Page.GetByTestId("item-main-menu-settings");
        await settings.HoverAsync(); // the mouse always moves onto an item before clicking it
        var before = await WaitForStateAsync(s => s.FocusedItem == "settings");

        await settings.ClickAsync();

        var state = await WaitForStateAsync(s => s.Audio.OneShotsPlayed == before.Audio.OneShotsPlayed + 1);
        CollectionAssert.AreEqual(new[] { "main-menu", "settings" }, state.Screens.ToArray());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HoverOnMenuItem_FocusesItSilently()
    {
        await UnlockAsync();

        await Page.GetByTestId("item-main-menu-settings").HoverAsync();

        var state = await WaitForStateAsync(s => s.FocusedItem == "settings");
        await WaitForStateAsync(s => s.Frame > state.Frame + 5);
        Assert.AreEqual(0, (await GetStateAsync()).Audio.OneShotsPlayed);
        Assert.AreEqual("true", await Page.GetByTestId("item-main-menu-settings").GetAttributeAsync("data-focused"));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyboardFocus_IsNotPulledBackByARestingMouse()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-settings").HoverAsync();
        await WaitForStateAsync(s => s.FocusedItem == "settings");

        await Page.Keyboard.PressAsync("ArrowUp");

        var state = await WaitForStateAsync(s => s.FocusedItem == "free-play");
        var resting = Stopwatch.StartNew();

        // Give a resting mouse its chance: the menu re-renders under it (which can fire pointer events) and a
        // few more frames run, any of which would move the focus if hover were handled per frame. Counting
        // only a few frames, plus some time for the browser's own pointer events, keeps the test valid on a
        // CI runner that renders in software at about one frame per second.
        await WaitForStateAsync(
            s => s.Frame >= state.Frame + 3 && resting.ElapsedMilliseconds >= 500,
            timeoutMs: 30_000);
        Assert.AreEqual("free-play", (await GetStateAsync()).FocusedItem);
    }

    [TestMethod]
    public async Task FirstKeyPress_UnlocksAudioAndStillNavigates()
    {
        await OpenMainMenuAsync();

        await Page.Keyboard.PressAsync("ArrowDown");

        var state = await WaitForStateAsync(s => s.Audio.State == "Running");
        Assert.AreEqual("settings", state.FocusedItem);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HiddenTab_SuspendsAudio_AndVisibleResumesIt()
    {
        await UnlockAsync();

        await SetVisibilityAsync("hidden");
        await WaitForStateAsync(s => s.Audio.State == "Suspended");
        await SetVisibilityAsync("visible");

        await WaitForStateAsync(s => s.Audio.State == "Running");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task WithoutWebAudio_GameRunsSilently()
    {
        await Page.AddInitScriptAsync("delete window.AudioContext; delete window.webkitAudioContext;");
        await OpenMainMenuAsync();

        await ClickEmptySpotAsync();
        await Page.Keyboard.PressAsync("ArrowDown");

        var state = await WaitForStateAsync(s => s.FocusedItem == "settings");
        Assert.AreEqual(("Unavailable", 0L, 0.0), (state.Audio.State, state.Audio.OneShotsPlayed, state.Audio.OutputLevel));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
