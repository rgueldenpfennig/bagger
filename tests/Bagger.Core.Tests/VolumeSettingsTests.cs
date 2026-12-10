using Bagger.Core.Audio;
using Bagger.Core.Localization;
using Bagger.Core.Settings;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class VolumeSettingsTests
{
    private static (GameShell Shell, FakeAudioDevice Audio) CreateShellWithSettingsOpen(PlayerSettings? settings = null)
    {
        var audio = new FakeAudioDevice();
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice(), settings: settings, audio: audio);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.SettingsItemId);
        shell.OnFrame(0); // plays the click of opening the settings
        audio.Submits.Clear();
        audio.Gains.Clear();
        return (shell, audio);
    }

    private static void Press(GameShell shell, string code, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            shell.OnKey(code, isDown: true);
            shell.OnKey(code, isDown: false);
        }
    }

    private static void FocusMasterVolume(GameShell shell) => shell.FocusItem(GameShell.SettingsScreenId, GameShell.MasterVolumeItemId);

    private static T Item<T>(GameShell shell, string id)
        where T : ScreenItem => (T)shell.Screens.Top!.Items.Single(item => item.Id == id);

    [TestMethod]
    public void SettingsScreen_ShowsBothVolumesAndTheSoundSwitch()
    {
        var (shell, _) = CreateShellWithSettingsOpen(new PlayerSettings("en", UnitSystem.Metric, new AudioVolume(30, 70, muted: true)));

        var master = Item<SliderItem>(shell, GameShell.MasterVolumeItemId);
        var effects = Item<SliderItem>(shell, GameShell.EffectsVolumeItemId);
        var sound = Item<OptionGroupItem>(shell, GameShell.SoundItemId);

        CollectionAssert.AreEqual(
            new[] { "0%", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" },
            master.Options.ToArray());
        Assert.AreEqual(("Master volume", 3), (master.Label, master.Selected));
        Assert.AreEqual(("Effects", 7), (effects.Label, effects.Selected));
        Assert.AreEqual("Sound", sound.Label);
        CollectionAssert.AreEqual(new[] { "On", "Off" }, sound.Options.ToArray());
        Assert.AreEqual(1, sound.Selected);
    }

    [TestMethod]
    public void SettingsScreen_InGerman_FormatsPercentagesWithASpace()
    {
        var (shell, _) = CreateShellWithSettingsOpen(new PlayerSettings("de", UnitSystem.Metric));

        var master = Item<SliderItem>(shell, GameShell.MasterVolumeItemId);
        var sound = Item<OptionGroupItem>(shell, GameShell.SoundItemId);

        Assert.AreEqual("Gesamtlautstärke", master.Label);
        Assert.AreEqual("80 %", master.Options[master.Selected]);
        Assert.AreEqual("Effekte", Item<SliderItem>(shell, GameShell.EffectsVolumeItemId).Label);
        Assert.AreEqual("Ton", sound.Label);
        CollectionAssert.AreEqual(new[] { "Ein", "Aus" }, sound.Options.ToArray());
    }

    [TestMethod]
    public void Shell_StartsWithTheSettingsVolume()
    {
        var volume = new AudioVolume(40, 60);
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice(), settings: new PlayerSettings("en", UnitSystem.Metric, volume));

        Assert.AreEqual(volume, shell.Sound.Volume);
        Assert.AreEqual(0.16, shell.Snapshot().Audio.MasterGain, 1e-9);
    }

    [TestMethod]
    public void MasterVolume_LeftAndRight_StepByTenPercentAndApplyAtOnce()
    {
        var (shell, audio) = CreateShellWithSettingsOpen();
        FocusMasterVolume(shell);

        Press(shell, "ArrowLeft");
        shell.OnFrame(16);
        var lowered = (shell.Settings.Volume.Master, shell.Sound.Volume.Master, audio.Gains[^1].Master);
        Press(shell, "ArrowRight", times: 3);
        shell.OnFrame(32);

        Assert.AreEqual((70, 70, 0.49f), lowered);
        Assert.AreEqual(100, shell.Settings.Volume.Master);
        Assert.AreEqual(1f, audio.Gains[^1].Master);
        Assert.AreEqual(100, shell.Settings.Volume.Effects, "Only the master changed.");
    }

    [TestMethod]
    public void MasterVolume_DownToZero_StopsThereWithMasterGainZero()
    {
        var (shell, _) = CreateShellWithSettingsOpen();
        FocusMasterVolume(shell);

        Press(shell, "ArrowLeft", times: 12);
        shell.OnFrame(16);

        var audio = shell.Snapshot().Audio;
        Assert.AreEqual((0, 0.0, false), (audio.MasterVolume, audio.MasterGain, audio.Muted));
    }

    [TestMethod]
    public void EffectsVolume_Change_AppliesToTheEffectsBus()
    {
        var (shell, audio) = CreateShellWithSettingsOpen();
        shell.FocusItem(GameShell.SettingsScreenId, GameShell.EffectsVolumeItemId);

        Press(shell, "ArrowLeft", times: 5);
        shell.OnFrame(16);

        Assert.AreEqual(50, shell.Settings.Volume.Effects);
        Assert.AreEqual((0.64f, 0.25f), audio.Gains[^1]);
        Assert.AreEqual(50, shell.Snapshot().Audio.EffectsVolume);
    }

    [TestMethod]
    public void VolumeChange_PlaysOnePreviewClickAtTheNewLevel()
    {
        var (shell, audio) = CreateShellWithSettingsOpen();
        FocusMasterVolume(shell);

        Press(shell, "ArrowLeft", times: 3); // three steps within one frame
        shell.OnFrame(16);

        CollectionAssert.AreEqual(new[] { MenuSounds.ClickClipId }, audio.PlayedClips.ToArray());
        Assert.AreEqual(0.25f, audio.Gains[^1].Master, "The preview goes out with the new gain.");
    }

    [TestMethod]
    public void VolumeChange_AtTheEnd_PlaysNoPreview()
    {
        var (shell, audio) = CreateShellWithSettingsOpen(new PlayerSettings("en", UnitSystem.Metric, new AudioVolume(100, 100)));
        FocusMasterVolume(shell);

        Press(shell, "ArrowRight");
        shell.OnFrame(16);

        Assert.IsEmpty(audio.PlayedClips);
    }

    [TestMethod]
    public void VolumeStepClicked_PlaysTheClickOnlyOnce()
    {
        var (shell, audio) = CreateShellWithSettingsOpen();

        shell.ActivateItem(GameShell.SettingsScreenId, GameShell.MasterVolumeItemId, 9); // the + button next to 80 %
        shell.OnFrame(16);

        Assert.AreEqual(90, shell.Settings.Volume.Master);
        CollectionAssert.AreEqual(new[] { MenuSounds.ClickClipId }, audio.PlayedClips.ToArray());
    }

    [TestMethod]
    public void SoundOff_MutesAndKeepsTheVolumes_SoundOnRestoresThem()
    {
        var (shell, audio) = CreateShellWithSettingsOpen(new PlayerSettings("en", UnitSystem.Metric, new AudioVolume(60, 90)));
        shell.FocusItem(GameShell.SettingsScreenId, GameShell.SoundItemId);

        Press(shell, "ArrowRight"); // Off
        shell.OnFrame(16);
        var muted = shell.Snapshot().Audio;
        Press(shell, "ArrowLeft"); // On
        shell.OnFrame(32);

        Assert.AreEqual((60, 90, true, 0.0), (muted.MasterVolume, muted.EffectsVolume, muted.Muted, muted.MasterGain));
        Assert.AreEqual(0f, audio.Gains[0].Master);
        Assert.AreEqual(new AudioVolume(60, 90), shell.Settings.Volume);
        Assert.AreEqual(0.36f, audio.Gains[^1].Master, 1e-6f);
        Assert.IsEmpty(audio.PlayedClips, "Switching the sound with Left/Right plays no preview.");
    }

    [TestMethod]
    public void VolumeChange_KeepsTheLocaleAndTheFocus()
    {
        var (shell, _) = CreateShellWithSettingsOpen();
        FocusMasterVolume(shell);
        var locale = shell.Locale;

        Press(shell, "ArrowLeft");

        Assert.AreSame(locale, shell.Locale);
        Assert.AreEqual(GameShell.MasterVolumeItemId, shell.Screens.Top!.FocusedItem?.Id);
        Assert.AreEqual(7, Item<SliderItem>(shell, GameShell.MasterVolumeItemId).Selected);
    }

    [TestMethod]
    public void VolumeChange_IsSavedThroughTheSettingsStore()
    {
        var storage = new FakeKeyValueStore();
        var store = new SettingsStore(storage);
        var settings = store.Load(["en-GB"]);
        settings.Changed += store.Save;
        var (shell, _) = CreateShellWithSettingsOpen(settings);
        FocusMasterVolume(shell);

        Press(shell, "ArrowLeft", times: 8);

        Assert.AreEqual(0, store.Load(["en-GB"]).Volume.Master);
    }
}
