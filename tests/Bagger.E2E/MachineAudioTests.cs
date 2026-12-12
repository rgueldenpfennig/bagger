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
    public async Task HoldW_TravelAndEngineRise_ThenFallBackWhenReleased()
    {
        await PlayWithSoundAsync();

        await Page.Keyboard.DownAsync("KeyW");
        var driving = await WaitForStateAsync(s =>
            s.Audio.Voice(MachineAudio.TracksVoice) is { Gain: > 0.1 } && s.Audio.Voice(MachineAudio.EngineVoice)!.Rate > Engine.IdlePitch + 0.2);
        await Page.Keyboard.UpAsync("KeyW");
        var stopped = await WaitForStateAsync(s =>
            s.Audio.Voice(MachineAudio.TracksVoice) is null && s.Audio.Voice(MachineAudio.EngineVoice)!.Rate <= Engine.IdlePitch + 1e-6);

        Assert.IsGreaterThan(0, driving.Audio.EngineLoad);
        Assert.AreEqual(0, stopped.Audio.EngineLoad, stopped.ToString());
        Assert.AreEqual(0, stopped.Excavator!.Speed, stopped.ToString());
        Assert.IsGreaterThan(0, stopped.Audio.OutputLevel, "The idling engine is heard.");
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
        await WaitForStateAsync(s => s.Audio.Voice(MachineAudio.TracksVoice) is not null);

        await Page.Keyboard.PressAsync("Escape");
        var paused = await WaitForStateAsync(s => s.GameState == "Paused" && s.Audio.Voices.Count == 1);
        await Page.Keyboard.UpAsync("KeyW");
        await Page.GetByTestId("item-pause-main-menu").ClickAsync();
        var mainMenu = await WaitForStateAsync(s => s.GameState == "MainMenu" && s.Audio.Voices.Count == 0);

        var idling = paused.Audio.Voices[0];
        Assert.AreEqual(MachineAudio.EngineVoice, idling.Id);
        Assert.AreEqual(Engine.PausedGain, idling.Gain, 1e-6, paused.ToString());
        Assert.AreEqual(Engine.IdlePitch, idling.Rate, 1e-6, paused.ToString());
        Assert.AreEqual("Running", mainMenu.Audio.State);
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
