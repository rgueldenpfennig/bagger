using Microsoft.Playwright;

namespace Bagger.E2E;

[TestClass]
public sealed class VolumeSettingsTests : BrowserTest
{
    private async Task OpenSettingsAsync()
    {
        await OpenMainMenuAsync();
        await Page.GetByTestId("item-main-menu-settings").ClickAsync();
        await WaitForStateAsync(s => s.Screens.Contains("settings") && s.FocusedItem == "language");
    }

    [TestMethod]
    public async Task Defaults_ShowMaster80Effects100SoundOn()
    {
        await OpenSettingsAsync();

        var state = await GetStateAsync();
        Assert.AreEqual((80, 100, false, 0.64), (state.Audio.MasterVolume, state.Audio.EffectsVolume, state.Audio.Muted, state.Audio.MasterGain));
        await Assertions.Expect(Page.GetByTestId("item-settings-master-volume-value")).ToHaveTextAsync("80%");
        await Assertions.Expect(Page.GetByTestId("item-settings-effects-volume-value")).ToHaveTextAsync("100%");
        Assert.AreEqual("true", await Page.GetByTestId("item-settings-sound-0").GetAttributeAsync("aria-checked"));
        Assert.IsTrue(await Page.GetByTestId("item-settings-effects-volume-increase").IsDisabledAsync(), "100 % is the top.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task KeyboardOnly_MasterVolumeToZero_MasterGainIsZeroAndKeptAfterReload()
    {
        await OpenSettingsAsync();
        await Page.Keyboard.PressAsync("ArrowDown"); // units
        await Page.Keyboard.PressAsync("ArrowDown"); // master volume
        await WaitForStateAsync(s => s.FocusedItem == "master-volume");

        for (var i = 0; i < 8; i++)
        {
            await Page.Keyboard.PressAsync("ArrowLeft");
        }

        var state = await WaitForStateAsync(s => s.Audio.MasterVolume == 0);
        Assert.AreEqual(0, state.Audio.MasterGain);
        var value = Page.GetByTestId("item-settings-master-volume-value");
        await Assertions.Expect(value).ToHaveTextAsync("0%");
        await Assertions.Expect(value).ToHaveAttributeAsync("aria-valuenow", "0");
        await Assertions.Expect(value).ToBeFocusedAsync();

        await Page.ReloadAsync();
        await Page.Locator("body[data-ready='true']").WaitForAsync(new LocatorWaitForOptions { Timeout = 60_000 });

        var reloaded = await GetStateAsync();
        Assert.AreEqual((0, 100, false, 0.0), (reloaded.Audio.MasterVolume, reloaded.Audio.EffectsVolume, reloaded.Audio.Muted, reloaded.Audio.MasterGain));
        StringAssert.Contains(
            await Page.EvaluateAsync<string>("() => localStorage.getItem('bagger.settings')"),
            "\"masterVolume\":0,\"effectsVolume\":100,\"muted\":false");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task StepButtons_ChangeTheEffectsVolume()
    {
        await OpenSettingsAsync();

        await Page.GetByTestId("item-settings-effects-volume-decrease").ClickAsync();
        await Page.GetByTestId("item-settings-effects-volume-decrease").ClickAsync();
        await WaitForStateAsync(s => s.Audio.EffectsVolume == 80);
        await Page.GetByTestId("item-settings-effects-volume-increase").ClickAsync();

        var state = await WaitForStateAsync(s => s.Audio.EffectsVolume == 90);
        Assert.AreEqual("effects-volume", state.FocusedItem);
        Assert.AreEqual(80, state.Audio.MasterVolume, "Only the effects changed.");
        await Assertions.Expect(Page.GetByTestId("item-settings-effects-volume-value")).ToHaveTextAsync("90%");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task SoundOff_MutesAndKeepsTheVolume()
    {
        await OpenSettingsAsync();

        await Page.GetByTestId("item-settings-sound-1").ClickAsync();

        var muted = await WaitForStateAsync(s => s.Audio.Muted);
        Assert.AreEqual((80, 0.0), (muted.Audio.MasterVolume, muted.Audio.MasterGain));
        await Assertions.Expect(Page.GetByTestId("item-settings-master-volume-value")).ToHaveTextAsync("80%");

        await Page.GetByTestId("item-settings-sound-0").ClickAsync();
        var on = await WaitForStateAsync(s => !s.Audio.Muted);
        Assert.AreEqual(0.64, on.Audio.MasterGain);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task VolumeChange_PlaysAPreview()
    {
        await OpenSettingsAsync(); // the click opening the settings unlocks audio
        await WaitForStateAsync(s => s.Audio.State == "Running");
        await Page.GetByTestId("item-settings-master-volume").HoverAsync();
        var before = await WaitForStateAsync(s => s.FocusedItem == "master-volume");

        await Page.Keyboard.PressAsync("ArrowLeft");

        var state = await WaitForStateAsync(s => s.Audio.OneShotsPlayed > before.Audio.OneShotsPlayed);
        Assert.AreEqual(before.Audio.OneShotsPlayed + 1, state.Audio.OneShotsPlayed);
        Assert.AreEqual(70, state.Audio.MasterVolume);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task German_ShowsPercentagesWithASpace()
    {
        await OpenSettingsAsync();

        await Page.GetByTestId("item-settings-language-1").ClickAsync();

        await Assertions.Expect(Page.GetByTestId("item-settings-master-volume-value")).ToHaveTextAsync("80 %");
        await Assertions.Expect(Page.GetByTestId("item-settings-master-volume")).ToContainTextAsync("Gesamtlautstärke");
        await Assertions.Expect(Page.GetByTestId("item-settings-sound-1")).ToHaveTextAsync("Aus");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
