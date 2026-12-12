using Bagger.Core.Audio;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class MachineAudioTests
{
    private const double StepSeconds = 1.0 / 60;
    private const float Eps = 1e-5f;

    private static readonly ControlInput Forward = new(1, 0, 0, 0, 0, 0);
    private static readonly ControlInput RaiseBoom = new(0, 0, 0, 1, 0, 0);
    private static readonly EngineSound Engine = BuiltInParts.House.EngineSound;
    private static readonly HydraulicsSound Hydraulics = BuiltInParts.House.HydraulicsSound;

    private long _tick;

    private void Run(GameScene scene, in ControlInput controls, int ticks = 1)
    {
        for (var i = 0; i < ticks; i++)
        {
            scene.Update(new GameTime(_tick++, StepSeconds), controls);
        }
    }

    // The voices AddVoices gives for the current state, as the device would receive them.
    private static (FakeAudioDevice Device, SoundPlayer Player) Listen(GameScene scene, double alpha = 1, bool paused = false)
    {
        var device = new FakeAudioDevice();
        var player = new SoundPlayer(device, MachineSounds.CreateClips());
        scene.MachineAudio.AddVoices(player, scene.Excavator, alpha, paused);
        player.EndFrame();
        return (device, player);
    }

    private static GameScene Wheeled()
    {
        var scene = new GameScene();
        Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection(BuiltInParts.Wheeled.Id, scene.Selection.ToolId), out _));
        return scene;
    }

    private static string[] VoiceIds(SoundPlayer player) => [.. player.Snapshot().Voices.Select(voice => voice.Id)];

    private static (GameShell Shell, FakeAudioDevice Audio, GameScene Scene) CreateShell()
    {
        var audio = new FakeAudioDevice();
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepSeconds, maxFrameSeconds: 1), scene: scene, audio: audio);
        shell.Start();
        return (shell, audio, scene);
    }

    [TestMethod]
    [DataRow(0f, 0f, 0f, 0f, 0f, 0f, 0f)]
    [DataRow(0.25f, 0f, 0f, 0f, 0f, 0f, 0.25f)]
    [DataRow(0f, 0f, -0.25f, 0.25f, 0f, 0f, 0.5f)]
    [DataRow(0.5f, -0.5f, 0f, 0f, 0.5f, 0f, 1f)]
    [DataRow(-1f, 0f, 0f, 0f, 0f, -1f, 1f)]
    public void DemandOf_SumsTheAbsoluteAxes_Clamped(float drive, float turn, float swing, float boom, float stick, float tool, float expected) =>
        Assert.AreEqual(expected, MachineAudio.DemandOf(new ControlInput(drive, turn, swing, boom, stick, tool)), Eps);

    [TestMethod]
    public void EngineLoad_FullInput_RisesToOneWithinTheTunedTime()
    {
        var scene = new GameScene();
        var ticks = (int)Math.Ceiling(1 / Engine.RiseRate / StepSeconds);

        Run(scene, Forward, ticks - 1);
        var before = scene.MachineAudio.EngineLoad;
        Run(scene, Forward);

        Assert.IsLessThan(1f, before, "It does not jump to full.");
        Assert.AreEqual(1f, scene.MachineAudio.EngineLoad, Eps);
        Assert.AreEqual(1f, scene.MachineAudio.Demand);
    }

    [TestMethod]
    public void EngineLoad_Released_FallsToIdleAtTheFallRate()
    {
        var scene = new GameScene();
        Run(scene, Forward, 60);
        var ticks = (int)Math.Ceiling(1 / Engine.FallRate / StepSeconds);

        Run(scene, ControlInput.None);
        var oneTick = scene.MachineAudio.EngineLoad;
        Run(scene, ControlInput.None, ticks - 1);

        Assert.AreEqual(1f - (Engine.FallRate * (float)StepSeconds), oneTick, Eps);
        Assert.AreEqual(0f, scene.MachineAudio.EngineLoad);
    }

    [TestMethod]
    public void Engine_PitchAndGainFollowTheLoad()
    {
        var scene = new GameScene();
        var idle = Listen(scene).Device.LoopSubmits[0].Single();

        Run(scene, Forward, 60);
        var full = Listen(scene).Device.LoopSubmits[0].First();

        Assert.AreEqual((MachineSounds.EngineClipId, Engine.IdleGain, Engine.IdlePitch), idle);
        Assert.AreEqual((MachineSounds.EngineClipId, Engine.FullGain, Engine.FullPitch), full);
    }

    [TestMethod]
    public void AddVoices_InterpolatesBetweenTheLastTwoTicks()
    {
        var scene = new GameScene();
        Run(scene, Forward, 3);
        var previous = Listen(scene, alpha: 0).Player.Snapshot().Voices[0];
        var current = Listen(scene, alpha: 1).Player.Snapshot().Voices[0];

        var halfway = Listen(scene, alpha: 0.5).Player.Snapshot().Voices[0];

        Assert.IsLessThan(current.Rate, previous.Rate);
        Assert.AreEqual((previous.Rate + current.Rate) / 2, halfway.Rate, Eps);
        Assert.AreEqual((previous.Gain + current.Gain) / 2, halfway.Gain, Eps);
    }

    [TestMethod]
    public void Hydraulics_AtRest_AreSilent()
    {
        var scene = new GameScene();

        Run(scene, ControlInput.None, 30);

        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice }, VoiceIds(Listen(scene).Player));
        Assert.AreEqual(0f, scene.MachineAudio.HydraulicsLevel);
    }

    [TestMethod]
    public void Hydraulics_MovingJoint_WhinesLouderWithTheJointSpeed()
    {
        var scene = new GameScene();
        Run(scene, RaiseBoom, 2);
        var starting = Listen(scene).Player.Snapshot().Voices.Single(voice => voice.Id == MachineAudio.HydraulicsVoice);

        Run(scene, RaiseBoom, 10);
        var moving = Listen(scene).Player.Snapshot().Voices.Single(voice => voice.Id == MachineAudio.HydraulicsVoice);

        Assert.IsGreaterThan(starting.Gain, moving.Gain);
        Assert.IsGreaterThan(starting.Rate, moving.Rate);
        Assert.IsLessThanOrEqualTo(Hydraulics.Gain, moving.Gain);
    }

    [TestMethod]
    public void Relief_HeldAgainstTheLimit_PlaysUntilReleased()
    {
        var scene = new GameScene();
        var boom = scene.Excavator.Definition.GetJoint(JointKind.Boom);

        Run(scene, RaiseBoom, 240);
        var held = scene.MachineAudio.IsRelieving;
        var voices = VoiceIds(Listen(scene).Player);
        Run(scene, ControlInput.None);

        Assert.AreEqual(boom.MaxAngle, scene.Excavator.Joints.Boom);
        Assert.IsTrue(held);
        CollectionAssert.Contains(voices, MachineAudio.ReliefVoice);
        Assert.IsFalse(scene.MachineAudio.IsRelieving, "Released: the relief stops with the next tick.");
        CollectionAssert.DoesNotContain(VoiceIds(Listen(scene).Player), MachineAudio.ReliefVoice);
    }

    [TestMethod]
    public void Relief_PushedAwayFromTheLimit_Stops()
    {
        var scene = new GameScene();
        Run(scene, RaiseBoom, 240);

        Run(scene, RaiseBoom with { Boom = -1 });
        var leaving = scene.MachineAudio.IsRelieving;
        Run(scene, RaiseBoom, 1);

        Assert.IsFalse(leaving);
        Assert.IsFalse(scene.MachineAudio.IsRelieving, "The boom left the limit, so pushing up again moves it.");
    }

    [TestMethod]
    public void Relief_BeforeTheLimitIsReached_IsSilent()
    {
        var scene = new GameScene();

        Run(scene, RaiseBoom, 30);

        Assert.IsFalse(scene.MachineAudio.IsRelieving);
    }

    [TestMethod]
    public void Relief_LimitOfAnotherMachine_IsIgnored()
    {
        var scene = new GameScene();
        Run(scene, RaiseBoom, 240);

        Assert.IsTrue(scene.TryRespawn(scene.Selection, out _));
        scene.World.Events.Publish(new Simulation.JointLimitReached(new Simulation.EntityId(1), JointKind.Boom, IsMaximum: true));
        Run(scene, RaiseBoom, 2);

        Assert.IsFalse(scene.MachineAudio.IsRelieving);
    }

    [TestMethod]
    public void ToolChanged_OfAnotherMachine_IsSilent()
    {
        var scene = new GameScene();

        scene.World.Events.Publish(new Simulation.ToolChanged(new Simulation.EntityId(99), "bucket"));
        Run(scene, ControlInput.None);

        Assert.IsEmpty(Listen(scene).Device.PlayedClips);
    }

    [TestMethod]
    public void Travel_Wheeled_RollsLouderAndHigherWithTheSpeed()
    {
        var scene = Wheeled();
        Run(scene, Forward, 10);
        var slow = Listen(scene).Player.Snapshot().Voices.Single(voice => voice.Id == MachineAudio.TyresVoice);

        Run(scene, Forward, 120);
        var fast = Listen(scene).Player.Snapshot().Voices.Single(voice => voice.Id == MachineAudio.TyresVoice);

        Assert.IsGreaterThan(slow.Gain, fast.Gain);
        Assert.IsGreaterThan(slow.Rate, fast.Rate);
        Assert.AreEqual(BuiltInParts.Wheeled.TravelSound.Gain * scene.MachineAudio.TravelLevel, fast.Gain, Eps);
    }

    [TestMethod]
    public void Travel_Tracked_IsMutedForNow()
    {
        var scene = new GameScene();

        Run(scene, Forward, 120);

        Assert.AreEqual(0f, BuiltInParts.Tracked.TravelSound.Gain, "Muted until the track clatter is tuned.");
        Assert.IsGreaterThan(0f, scene.MachineAudio.TravelLevel);
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice }, VoiceIds(Listen(scene).Player));
    }

    [TestMethod]
    public void Travel_TrackedWithAGain_ClattersAtFullSpeed()
    {
        var travel = BuiltInParts.Tracked.TravelSound with { Gain = 0.6f };
        var tracked = BuiltInParts.Tracked with { TravelSound = travel };
        var catalog = new PartsCatalog([tracked], [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick);
        var scene = new GameScene(catalog);

        Run(scene, Forward, 180);

        var (device, player) = Listen(scene);
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice, MachineAudio.TracksVoice }, VoiceIds(player));
        Assert.AreEqual((MachineSounds.TracksClipId, travel.Gain, travel.MaxPitch), device.LoopSubmits[0][1]);
    }

    [TestMethod]
    public void Travel_AfterRespawnAsWheeled_RollsOnTyres()
    {
        var scene = Wheeled();

        Run(scene, Forward, 30);

        var (device, player) = Listen(scene);
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice, MachineAudio.TyresVoice }, VoiceIds(player));
        Assert.AreEqual(MachineSounds.TyresClipId, device.LoopSubmits[0][1].ClipId);
    }

    [TestMethod]
    public void Travel_Standing_IsSilent()
    {
        var scene = Wheeled();

        Run(scene, ControlInput.None, 10);

        Assert.AreEqual(0f, scene.MachineAudio.TravelLevel);
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice }, VoiceIds(Listen(scene).Player));
    }

    [TestMethod]
    public void TravelClipFor_UnknownUndercarriage_Throws() =>
        Assert.ThrowsExactly<ArgumentException>(() => MachineSounds.TravelClipFor(new HoverUndercarriage { TravelSound = BuiltInParts.Tracked.TravelSound }));

    [TestMethod]
    public void ToolChanged_PlaysTheClunkOnce()
    {
        var scene = new GameScene();

        Run(scene, ControlInput.None with { ChangeTool = true });
        var first = Listen(scene).Device;
        var second = Listen(scene).Device;

        CollectionAssert.AreEqual(new[] { MachineSounds.ToolClunkClipId }, first.PlayedClips.ToArray());
        Assert.IsEmpty(second.PlayedClips);
    }

    [TestMethod]
    public void Respawn_StartsTheNewMachineAtIdle()
    {
        var scene = new GameScene();
        Run(scene, Forward, 30);

        Assert.IsTrue(scene.TryRespawn(scene.Selection, out _));

        Assert.AreEqual((0f, 0f, 0f, 0f), (scene.MachineAudio.EngineLoad, scene.MachineAudio.Demand, scene.MachineAudio.TravelLevel, scene.MachineAudio.HydraulicsLevel));
    }

    [TestMethod]
    public void AddVoices_Paused_OnlyIdlesQuietlyAndDropsTheClunk()
    {
        var scene = new GameScene();
        Run(scene, Forward with { Boom = 1, ChangeTool = true }, 1);
        Run(scene, Forward with { Boom = 1 }, 30);

        var (device, _) = Listen(scene, paused: true);
        var resumed = Listen(scene).Device;

        CollectionAssert.AreEqual(new[] { (MachineSounds.EngineClipId, Engine.PausedGain, Engine.IdlePitch) }, device.LoopSubmits[0]);
        Assert.IsEmpty(device.PlayedClips);
        Assert.IsEmpty(resumed.PlayedClips);
    }

    [TestMethod]
    public void AddVoices_NullArguments_Throw()
    {
        var scene = new GameScene();
        var player = new SoundPlayer(new FakeAudioDevice(), MachineSounds.CreateClips());

        Assert.ThrowsExactly<ArgumentNullException>(() => scene.MachineAudio.AddVoices(null!, scene.Excavator, 1, paused: false));
        Assert.ThrowsExactly<ArgumentNullException>(() => scene.MachineAudio.AddVoices(player, null!, 1, paused: false));
        Assert.ThrowsExactly<ArgumentNullException>(() => scene.MachineAudio.Step(null!, ControlInput.None, 1));
    }

    [TestMethod]
    public void Shell_Playing_SendsTheMachineVoicesWithTheFrame()
    {
        var (shell, audio, _) = CreateShell();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnFrame(0);

        shell.OnKey("KeyW", isDown: true);
        for (var frame = 1; frame <= 30; frame++)
        {
            shell.OnFrame(frame * 1000 * StepSeconds);
        }

        shell.OnKey("KeyI", isDown: true);
        for (var frame = 31; frame <= 40; frame++)
        {
            shell.OnFrame(frame * 1000 * StepSeconds);
        }

        var snapshot = shell.Snapshot().Audio;
        CollectionAssert.AreEqual(new[] { MachineAudio.EngineVoice, MachineAudio.HydraulicsVoice }, snapshot.Voices.Select(voice => voice.Id).ToArray());
        Assert.IsGreaterThan(Engine.IdlePitch, snapshot.Voices[0].Rate);
        Assert.IsGreaterThan(0.0, snapshot.EngineLoad);
        Assert.HasCount(2, audio.LoopSubmits[^1]);
    }

    [TestMethod]
    public void Shell_Paused_IdlesQuietly_AndMainMenuIsSilent()
    {
        var (shell, audio, _) = CreateShell();
        shell.OnFrame(0);
        var mainMenu = audio.LoopSubmits[^1];
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnKey("KeyW", isDown: true);
        for (var frame = 1; frame <= 30; frame++)
        {
            shell.OnFrame(frame * 1000 * StepSeconds);
        }

        shell.OnKey("Escape", isDown: true);
        shell.OnFrame(31 * 1000 * StepSeconds);
        var paused = audio.LoopSubmits[^1];
        shell.ActivateItem(GameShell.PauseScreenId, GameShell.MainMenuItemId);
        shell.OnFrame(32 * 1000 * StepSeconds);

        Assert.IsEmpty(mainMenu, "Silent in the main menu before playing.");
        CollectionAssert.AreEqual(new[] { (MachineSounds.EngineClipId, Engine.PausedGain, Engine.IdlePitch) }, paused);
        Assert.IsEmpty(audio.LoopSubmits[^1], "Silent again after returning to the main menu: no voice stays on.");
        Assert.IsEmpty(shell.Snapshot().Audio.Voices);
    }

    [TestMethod]
    public void Clips_LoopsAreSeamlessAndDeterministic()
    {
        var clips = MachineSounds.CreateClips();
        var again = MachineSounds.CreateClips();
        SynthParameters[] loops = [MachineSounds.Engine, MachineSounds.Hydraulics, MachineSounds.Relief, MachineSounds.Tracks, MachineSounds.Tyres];

        Assert.HasCount(6, clips);
        CollectionAssert.AreEqual(
            new[] { MachineSounds.EngineClipId, MachineSounds.HydraulicsClipId, MachineSounds.ReliefClipId, MachineSounds.TracksClipId, MachineSounds.TyresClipId },
            MachineSounds.LoopClipIds.ToArray());
        for (var i = 0; i < clips.Count; i++)
        {
            CollectionAssert.AreEqual(clips[i].Samples.ToArray(), again[i].Samples.ToArray());
        }

        foreach (var loop in loops)
        {
            var length = loop.Envelope.Duration;
            Assert.AreEqual((0f, 0f), (loop.Envelope.Attack, loop.Envelope.Release), $"{loop}: no fade in or out");
            Assert.AreEqual(loop.Frequency, loop.EndFrequency, $"{loop}: no glide");
            Assert.AreEqual(Math.Round(loop.Frequency * length), loop.Frequency * length, 1e-4, $"{loop}: whole periods");
            Assert.AreEqual(Math.Round(loop.Pulse * length), loop.Pulse * length, 1e-4, $"{loop}: whole pulses");
        }

        Assert.IsLessThan(0.5, clips.Single(clip => clip.Id == MachineSounds.ToolClunkClipId).Duration, "The clunk is short.");
    }

    private sealed record HoverUndercarriage() : Undercarriage("hover", "part.hover", 1f, default)
    {
        public override BoundingBox Bounds => new(System.Numerics.Vector3.Zero, System.Numerics.Vector3.One);
    }
}
