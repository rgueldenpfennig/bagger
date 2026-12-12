using Bagger.Core.Audio;
using Bagger.Core.Excavators;

namespace Bagger.E2E;

/// <summary>The excavator's engine, hydraulics, relief and travel voices in the real app (audio unlocked by the click on free play).</summary>
[TestClass]
public sealed class MachineAudioTests : BrowserTest
{
    private static readonly EngineSound Engine = BuiltInParts.House.EngineSound;

    private async Task<EngineState> PlayWithSoundAsync()
    {
        await OpenGameAsync();
        return await WaitForStateAsync(s => s.Audio.State == "Running" && s.Audio.Voice(MachineAudio.EngineVoice) is not null);
    }

    [TestMethod]
    public async Task Playing_EngineIdles()
    {
        var state = await PlayWithSoundAsync();

        var engine = state.Audio.Voice(MachineAudio.EngineVoice)!;
        Assert.AreEqual(Engine.IdlePitch, engine.Rate, 1e-6, state.ToString());
        Assert.AreEqual(Engine.IdleGain, engine.Gain, 1e-6, state.ToString());
        Assert.AreEqual(0, state.Audio.EngineLoad);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HoldW_EngineRevsUp_ThenFallsBackWhenReleased_TracksStayMuted()
    {
        await PlayWithSoundAsync();

        await Page.Keyboard.DownAsync("KeyW");
        var driving = await WaitForStateAsync(s => s.Excavator!.Speed > 1 && s.Audio.Voice(MachineAudio.EngineVoice)!.Rate > Engine.IdlePitch + 0.2);
        await Page.Keyboard.UpAsync("KeyW");
        var stopped = await WaitForStateAsync(s => s.Excavator!.Speed == 0 && s.Audio.Voice(MachineAudio.EngineVoice)!.Rate <= Engine.IdlePitch + 1e-6);

        Assert.IsGreaterThan(0, driving.Audio.EngineLoad);
        Assert.IsNull(driving.Audio.Voice(MachineAudio.TracksVoice), "The track sound is muted for now. " + driving);
        Assert.AreEqual(0, stopped.Audio.EngineLoad, stopped.ToString());
        Assert.IsGreaterThan(0, stopped.Audio.OutputLevel, "The idling engine is heard.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HoldW_Wheeled_TyresRise_ThenFallSilentWhenReleased()
    {
        await PlayWithSoundAsync();
        await Page.GetByTestId("garage-button").ClickAsync();
        await Page.GetByTestId("item-garage-undercarriage-1").ClickAsync();
        await Page.GetByTestId("item-garage-respawn").ClickAsync();
        await WaitForStateAsync(s => s.GameState == "Playing" && s.Excavator?.Undercarriage == "wheeled" && s.Screens.Count == 0);

        await Page.Keyboard.DownAsync("KeyW");
        var driving = await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.TyresVoice) is { Gain: > 0.1 });
        await Page.Keyboard.UpAsync("KeyW");
        var stopped = await WaitForStateAsync(s => s.Excavator!.Speed == 0 && s.Audio.Voice(MachineAudio.TyresVoice) is null);

        Assert.IsGreaterThan(BuiltInParts.Wheeled.TravelSound.MinPitch, driving.Audio.Voice(MachineAudio.TyresVoice)!.Rate, driving.ToString());
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice }, stopped.Audio.Voices.Select(voice => voice.Id).ToArray(), stopped.ToString());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task HoldI_AtTheBoomsUpperLimit_PlaysTheRelief()
    {
        await PlayWithSoundAsync();
        var maxBoom = BuiltInParts.House.BoomJoint.MaxAngle;

        await Page.Keyboard.DownAsync("KeyI");
        var moving = await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.HydraulicsVoice) is not null);
        var relieving = await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.ReliefVoice) is not null);
        await Page.Keyboard.UpAsync("KeyI");
        var released = await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.ReliefVoice) is null);

        Assert.IsNull(moving.Audio.Voice(MachineAudio.ReliefVoice), "No relief while the boom still moves.");
        Assert.AreEqual(maxBoom, relieving.Excavator!.Joints.Boom, 1e-6, relieving.ToString());
        Assert.AreEqual(maxBoom, released.Excavator!.Joints.Boom, 1e-6, "The boom stays up, only the relief stops.");
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Pause_EngineIdlesQuietly_AndTheMainMenuIsSilent()
    {
        await PlayWithSoundAsync();
        await Page.Keyboard.DownAsync("KeyW");
        await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.EngineVoice)!.Rate > Engine.IdlePitch + 0.2);

        await Page.Keyboard.PressAsync("Escape");
        // The snapshot can show the pause before the next frame has sent its voices, so wait for the quiet engine itself.
        var paused = await WaitForStateAsync(s => s.GameState == "Paused" && Math.Abs(s.Audio.Voice(MachineAudio.EngineVoice)!.Gain - Engine.PausedGain) < 1e-6);
        await Page.Keyboard.UpAsync("KeyW");
        await Page.GetByTestId("item-pause-main-menu").ClickAsync();
        var mainMenu = await WaitForStateAsync(s => s.GameState == "MainMenu" && s.Audio.Voices.Count == 0);

        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice }, paused.Audio.Voices.Select(voice => voice.Id).ToArray(), paused.ToString());
        Assert.AreEqual(Engine.IdlePitch, paused.Audio.Voices[0].Rate, 1e-6, paused.ToString());
        Assert.AreEqual("Running", mainMenu.Audio.State);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
