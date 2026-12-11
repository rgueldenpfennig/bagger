using Bagger.Core.Audio;
using Bagger.Core.Diagnostics;
using Bagger.Core.Timing;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class AudioTests
{
    private static readonly SoundClip ClipA = new(1, 48_000, [0.5f, -0.5f]);
    private static readonly SoundClip ClipB = new(2, 48_000, [0.25f]);

    private static (GameShell Shell, FakeAudioDevice Audio) CreateShell(AudioState state = AudioState.Running)
    {
        var audio = new FakeAudioDevice(state);
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice(), audio: audio);
        shell.Start();
        return (shell, audio);
    }

    private static void Press(GameShell shell, string code)
    {
        shell.OnKey(code, isDown: true);
        shell.OnKey(code, isDown: false);
    }

    [TestMethod]
    public void AudioBatch_StoresVoicesAndGrows()
    {
        var batch = new AudioBatch(capacity: 1);

        batch.AddOneShot(3, 0.5f, 2f);
        batch.AddOneShot(4);

        Assert.AreEqual(2, batch.Count);
        Assert.AreEqual((3, 0.5f, 2f), batch[0]);
        Assert.AreEqual((4, 1f, 1f), batch[1]);
        CollectionAssert.AreEqual(new[] { 3f, 0.5f, 2f, 4f, 1f, 1f }, batch.Voices.ToArray());
        batch.Clear();
        Assert.AreEqual(0, batch.Count);
        Assert.IsTrue(batch.Voices.IsEmpty);
    }

    [TestMethod]
    public void AudioBatch_StoresLoopsApartFromOneShotsAndGrows()
    {
        var batch = new AudioBatch(capacity: 1);

        batch.AddOneShot(9);
        batch.AddLoop(3, 0.5f, 2f);
        batch.AddLoop(4, 0f, 1f);

        Assert.AreEqual((1, 2), (batch.Count, batch.LoopCount));
        Assert.AreEqual((3, 0.5f, 2f), batch.GetLoop(0));
        CollectionAssert.AreEqual(new[] { 3f, 0.5f, 2f, 4f, 0f, 1f }, batch.Loops.ToArray());
        batch.Clear();
        Assert.AreEqual((0, 0), (batch.Count, batch.LoopCount));
        Assert.IsTrue(batch.Loops.IsEmpty);
    }

    [TestMethod]
    public void AudioBatch_InvalidLoops_Throw()
    {
        var batch = new AudioBatch();
        batch.AddLoop(1, 1f, 1f);

        Assert.ThrowsExactly<ArgumentException>(() => batch.AddLoop(1, 0.5f, 1f), "A clip loops at most once.");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddLoop(-1, 1f, 1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddLoop(2, -1f, 1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddLoop(2, 1f, 0f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.GetLoop(1));
    }

    [TestMethod]
    public void SoundPlayer_Loops_GoOutWithTheFrameAndOnlyWhileAskedFor()
    {
        var device = new FakeAudioDevice();
        var player = new SoundPlayer(device, [ClipA, ClipB]);

        Assert.IsTrue(player.PlayLoop("hum", ClipA.Id, 0.5f, 1.25f));
        player.PlayOneShot(ClipB.Id);
        player.EndFrame();
        var playing = player.Snapshot().Voices;
        player.EndFrame();

        CollectionAssert.AreEqual(new[] { (ClipA.Id, 0.5f, 1.25f) }, device.LoopSubmits[0]);
        CollectionAssert.AreEqual(new[] { (ClipB.Id, 1f, 1f) }, device.Submits[0]);
        Assert.AreEqual(new VoiceSnapshot("hum", 0.5, 1.25), playing.Single());
        Assert.IsEmpty(device.LoopSubmits[1], "A loop that is not asked for again stops.");
        Assert.IsEmpty(player.Snapshot().Voices);
    }

    [TestMethod]
    public void SoundPlayer_NotRunning_DropsLoops()
    {
        var device = new FakeAudioDevice(AudioState.Locked);
        var player = new SoundPlayer(device, [ClipA]);

        var played = player.PlayLoop("hum", ClipA.Id, 1f, 1f);
        player.EndFrame();

        Assert.IsFalse(played);
        Assert.IsEmpty(device.LoopSubmits);
        Assert.IsEmpty(player.Snapshot().Voices);
        Assert.ThrowsExactly<ArgumentException>(() => player.PlayLoop("hum", 99, 1f, 1f));
        Assert.ThrowsExactly<ArgumentException>(() => player.PlayLoop(string.Empty, ClipA.Id, 1f, 1f));
    }

    [TestMethod]
    public void AudioBatch_InvalidArguments_Throw()
    {
        var batch = new AudioBatch();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AudioBatch(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddOneShot(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddOneShot(1, gain: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.AddOneShot(1, pitch: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch[0]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch[-1]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.MasterGain = -0.1f);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.EffectsGain = -0.1f);
    }

    [TestMethod]
    public void AudioBatch_GainsStartAtOneAndSurviveClear()
    {
        var batch = new AudioBatch();
        var initial = (batch.MasterGain, batch.EffectsGain);

        batch.MasterGain = 0.25f;
        batch.EffectsGain = 0.5f;
        batch.Clear();

        Assert.AreEqual((1f, 1f), initial);
        Assert.AreEqual((0.25f, 0.5f), (batch.MasterGain, batch.EffectsGain));
    }

    [TestMethod]
    public void SoundPlayer_SubmitsTheVolumeGainsEveryFrame()
    {
        var device = new FakeAudioDevice();
        var player = new SoundPlayer(device, [ClipA]);

        player.EndFrame();
        player.Volume = new AudioVolume(50, 30);
        player.EndFrame();
        player.Volume = player.Volume with { Muted = true };
        player.EndFrame();

        CollectionAssert.AreEqual(new[] { (0.64f, 1f), (0.25f, 0.09f), (0f, 0.09f) }, device.Gains);
        Assert.AreEqual(
            AudioSnapshot.Unavailable with { State = AudioState.Running, MasterVolume = 50, EffectsVolume = 30, Muted = true, MasterGain = 0 },
            player.Snapshot());
    }

    [TestMethod]
    public void SoundPlayer_Running_LoadsClipsOnceAndSubmitsOneBatchPerFrame()
    {
        var device = new FakeAudioDevice { Level = 0.2 };
        var player = new SoundPlayer(device, [ClipA, ClipB]);

        Assert.IsTrue(player.PlayOneShot(1));
        Assert.IsTrue(player.PlayOneShot(2, 0.5f, 1.5f));
        player.EndFrame();
        player.EndFrame();

        CollectionAssert.AreEqual(new[] { ClipA, ClipB }, device.LoadedClips);
        Assert.HasCount(2, device.Submits);
        CollectionAssert.AreEqual(new[] { (1, 1f, 1f), (2, 0.5f, 1.5f) }, device.Submits[0]);
        Assert.IsEmpty(device.Submits[1]);
        Assert.AreEqual(2, player.OneShotsPlayed);
        Assert.AreEqual(AudioSnapshot.Unavailable with { State = AudioState.Running, OneShotsPlayed = 2, OutputLevel = 0.2 }, player.Snapshot());
    }

    [TestMethod]
    [DataRow(AudioState.Locked)]
    [DataRow(AudioState.Suspended)]
    [DataRow(AudioState.Unavailable)]
    public void SoundPlayer_NotRunning_AttemptsNothing(AudioState state)
    {
        var device = new FakeAudioDevice(state) { Level = 0.5 };
        var player = new SoundPlayer(device, [ClipA]);

        Assert.IsFalse(player.PlayOneShot(1));
        player.EndFrame();

        Assert.IsEmpty(device.LoadedClips);
        Assert.IsEmpty(device.Submits);
        Assert.AreEqual(AudioSnapshot.Unavailable with { State = state }, player.Snapshot());
    }

    [TestMethod]
    public void SoundPlayer_Unlocked_LoadsClipsAndPlaysOnlyNewSounds()
    {
        var device = new FakeAudioDevice(AudioState.Locked);
        var player = new SoundPlayer(device, [ClipA]);
        player.PlayOneShot(1);
        player.EndFrame();

        device.State = AudioState.Running;
        player.EndFrame();
        player.PlayOneShot(1);
        player.EndFrame();

        Assert.HasCount(1, device.LoadedClips);
        Assert.IsEmpty(device.Submits[0]);
        Assert.HasCount(1, device.Submits[1]);
        Assert.AreEqual(1, player.OneShotsPlayed);
    }

    [TestMethod]
    public void SoundPlayer_SuspendedAndResumed_DropsSoundsAndKeepsClips()
    {
        var device = new FakeAudioDevice { Level = 0.3 };
        var player = new SoundPlayer(device, [ClipA]);
        player.EndFrame();

        device.State = AudioState.Suspended;
        player.PlayOneShot(1);
        player.EndFrame();
        var suspendedLevel = player.OutputLevel;
        device.State = AudioState.Running;
        player.EndFrame();

        Assert.AreEqual(0, suspendedLevel);
        Assert.HasCount(1, device.LoadedClips);
        Assert.HasCount(2, device.Submits);
        Assert.IsTrue(device.Submits.All(voices => voices.Length == 0));
        Assert.AreEqual(0.3, player.OutputLevel);
    }

    [TestMethod]
    public void SoundPlayer_InvalidArguments_Throw()
    {
        var player = new SoundPlayer(new FakeAudioDevice(), [ClipA]);

        Assert.ThrowsExactly<ArgumentNullException>(() => new SoundPlayer(null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SoundPlayer(new FakeAudioDevice(), null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SoundPlayer(new FakeAudioDevice(), [null!]));
        Assert.ThrowsExactly<ArgumentException>(() => new SoundPlayer(new FakeAudioDevice(), [ClipA, ClipA]));
        Assert.ThrowsExactly<ArgumentException>(() => player.PlayOneShot(99));
    }

    [TestMethod]
    public void SilentAudioDevice_IsUnavailableAndSilent()
    {
        var device = SilentAudioDevice.Instance;

        device.LoadClip(ClipA);

        Assert.AreEqual(AudioState.Unavailable, device.State);
        Assert.AreEqual(0, device.Submit(new AudioBatch()));
        Assert.ThrowsExactly<ArgumentNullException>(() => device.LoadClip(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => device.Submit(null!));
    }

    [TestMethod]
    public void MenuSounds_OneShortDeterministicClick()
    {
        var clips = MenuSounds.CreateClips();
        var again = MenuSounds.CreateClips();

        Assert.HasCount(1, clips);
        Assert.AreEqual(MenuSounds.ClickClipId, clips[0].Id);
        Assert.AreEqual(SoundClip.DefaultSampleRate, clips[0].SampleRate);
        Assert.IsLessThan(0.1, clips[0].Duration, "The click is short.");
        CollectionAssert.AreEqual(SoundSynth.Render(MenuSounds.Click), clips[0].Samples.ToArray());
        CollectionAssert.AreEqual(clips[0].Samples.ToArray(), again[0].Samples.ToArray());
    }

    [TestMethod]
    [DataRow(ScreenFeedback.FocusMoved, null)]
    [DataRow(ScreenFeedback.OptionChanged, null)]
    [DataRow(ScreenFeedback.Confirmed, MenuSounds.ClickClipId)]
    [DataRow(ScreenFeedback.Back, null)]
    public void MenuSounds_ClipFor_ClicksOnlyOnConfirm(ScreenFeedback feedback, int? clipId) =>
        Assert.AreEqual(clipId, MenuSounds.ClipFor(feedback));

    [TestMethod]
    [DataRow("Enter")]
    [DataRow("Space")]
    public void Shell_ConfirmKey_PlaysTheClickWithTheNextFrame(string key)
    {
        var (shell, audio) = CreateShell();
        shell.OnFrame(0);

        Press(shell, key);
        shell.OnFrame(16);

        CollectionAssert.AreEqual(new[] { MenuSounds.ClickClipId }, audio.PlayedClips.ToArray());
        Assert.AreEqual(1, shell.Snapshot().Audio.OneShotsPlayed);
    }

    [TestMethod]
    [DataRow("ArrowDown")]
    [DataRow("ArrowUp")]
    [DataRow("Tab")]
    [DataRow("Escape")]
    public void Shell_FocusMoveAndBack_AreSilent(string key)
    {
        var (shell, audio) = CreateShell();
        Press(shell, "ArrowDown"); // settings
        Press(shell, "Enter"); // opens the settings, language focused
        shell.OnFrame(0);
        var before = shell.Sound.OneShotsPlayed;

        Press(shell, key);
        shell.OnFrame(16);

        Assert.AreEqual(before, shell.Sound.OneShotsPlayed);
        Assert.IsEmpty(audio.Submits[^1]);
    }

    [TestMethod]
    public void Shell_OptionChangeWithArrows_IsSilent()
    {
        var (shell, audio) = CreateShell();
        Press(shell, "ArrowDown"); // settings
        Press(shell, "Enter"); // opens the settings, language focused
        shell.OnFrame(0);

        Press(shell, "ArrowRight");
        shell.OnFrame(16);

        Assert.AreNotEqual("en", shell.Settings.Language, "The option changed.");
        CollectionAssert.AreEqual(new[] { MenuSounds.ClickClipId }, audio.PlayedClips.ToArray(), "Only the Enter that opened the settings clicked.");
    }

    [TestMethod]
    public void Shell_CommandThatChangesNothing_PlaysNothing()
    {
        var (shell, audio) = CreateShell();

        Press(shell, "ArrowLeft"); // free play is a button: there is no option to move
        shell.OnFrame(0);

        Assert.IsEmpty(audio.PlayedClips);
        Assert.AreEqual(0, shell.Sound.OneShotsPlayed);
    }

    [TestMethod]
    public void Shell_ClickedItem_PlaysClick()
    {
        var (shell, audio) = CreateShell();

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.SettingsItemId);
        shell.OnFrame(0);

        CollectionAssert.AreEqual(new[] { MenuSounds.ClickClipId }, audio.PlayedClips.ToArray());
    }

    [TestMethod]
    public void Shell_HoveredItem_TakesTheFocusSilently()
    {
        var (shell, audio) = CreateShell();

        shell.FocusItem(GameShell.MainMenuScreenId, GameShell.SettingsItemId);
        shell.OnFrame(0);

        Assert.AreEqual(GameShell.SettingsItemId, shell.Snapshot().FocusedItem);
        Assert.IsEmpty(audio.PlayedClips);
    }

    [TestMethod]
    public void Shell_ClickOnScreenNoLongerOnTop_PlaysNothing()
    {
        var (shell, audio) = CreateShell();

        shell.ActivateItem(GameShell.PauseScreenId, GameShell.ResumeItemId);
        shell.OnFrame(0);

        Assert.IsEmpty(audio.PlayedClips);
    }

    [TestMethod]
    public void Shell_Locked_PlaysNothingAndReportsLocked()
    {
        var (shell, audio) = CreateShell(AudioState.Locked);

        Press(shell, "Enter");
        shell.OnFrame(0);

        Assert.IsEmpty(audio.Submits);
        Assert.IsEmpty(audio.LoadedClips);
        Assert.AreEqual(AudioSnapshot.Unavailable with { State = AudioState.Locked }, shell.Snapshot().Audio);
    }

    [TestMethod]
    public void Shell_WithoutAudioDevice_RunsAndReportsUnavailable()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());
        shell.Start();

        Press(shell, "ArrowDown");
        shell.OnFrame(0);

        Assert.AreEqual(AudioSnapshot.Unavailable, shell.Snapshot().Audio);
        Assert.AreEqual("settings", shell.Snapshot().FocusedItem);
    }

    [TestMethod]
    public void AudioSnapshot_ComparesVoicesByValue()
    {
        var playing = AudioSnapshot.Unavailable with { Voices = [new VoiceSnapshot("engine", 0.5, 1)], EngineLoad = 0.25 };
        var same = AudioSnapshot.Unavailable with { Voices = [new VoiceSnapshot("engine", 0.5, 1)], EngineLoad = 0.25 };

        Assert.AreEqual(playing, same);
        Assert.AreEqual(playing.GetHashCode(), same.GetHashCode());
        Assert.AreNotEqual(playing, same with { Voices = [new VoiceSnapshot("engine", 0.5, 1.5)] });
        Assert.AreNotEqual(playing, same with { EngineLoad = 0.5 });
        Assert.AreNotEqual(playing, AudioSnapshot.Unavailable);
        Assert.IsFalse(playing.Equals(null));
    }

    [TestMethod]
    public void EngineSnapshotJson_ContainsTheAudioSection()
    {
        var (shell, _) = CreateShell();
        Press(shell, "Enter");
        shell.OnFrame(0);

        var json = EngineSnapshotJson.Serialize(shell.Snapshot());

        StringAssert.Contains(json, "\"audio\":{\"state\":\"Running\",\"oneShotsPlayed\":1,\"outputLevel\":0,\"masterVolume\":80,\"effectsVolume\":100,\"muted\":false,\"masterGain\":0.64,\"voices\":[],\"engineLoad\":0}");
        Assert.AreEqual(shell.Snapshot().Audio, EngineSnapshotJson.Deserialize(json).Audio);
    }

    [TestMethod]
    public void Simulation_SameInputs_SameSnapshotWithAndWithoutAudio()
    {
        static string Run(IAudioDevice? audio)
        {
            var scene = new GameScene();
            var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(1.0 / 60, maxFrameSeconds: 1), scene: scene, audio: audio);
            shell.Start();
            var time = 0.0;
            void Frame() => shell.OnFrame(time += 1000.0 / 60);
            Frame();
            Press(shell, "ArrowDown");
            Press(shell, "ArrowUp");
            Press(shell, "Enter"); // free play
            Frame();
            shell.OnKey("KeyW", isDown: true);
            for (var i = 0; i < 30; i++)
            {
                Frame();
            }

            shell.OnKey("KeyW", isDown: false);
            Press(shell, "Escape"); // pause
            Press(shell, "Escape"); // resume
            for (var i = 0; i < 10; i++)
            {
                Frame();
            }

            return EngineSnapshotJson.Serialize(shell.Snapshot() with { Audio = AudioSnapshot.Unavailable });
        }

        var withAudio = Run(new FakeAudioDevice { Level = 0.4 });
        var without = Run(null);

        Assert.AreEqual(without, withAudio);
    }
}
