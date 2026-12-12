using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Simulation;
using Bagger.Core.States;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SceneEventsTests
{
    private const double StepSeconds = 1.0 / 60;

    private static readonly ControlInput RaiseBoom = new(0, 0, 0, 1, 0, 0);

    private static readonly ControlInput LowerBoom = new(0, 0, 0, -1, 0, 0);

    // Collects every delivered event of the scene's first types as text, in delivery order.
    private static List<string> Listen(World world)
    {
        var log = new List<string>();
        world.Events.Subscribe((in GameStateChanged e) => log.Add(e.ToString()));
        world.Events.Subscribe((in MachineSpawned e) => log.Add(e.ToString()));
        world.Events.Subscribe((in ToolChanged e) => log.Add(e.ToString()));
        world.Events.Subscribe((in JointLimitReached e) => log.Add(e.ToString()));
        return log;
    }

    private static void Step(GameScene scene, ref long tick, in ControlInput controls, int ticks = 1)
    {
        for (var i = 0; i < ticks; i++)
        {
            scene.Update(new GameTime(tick++, StepSeconds), controls);
        }
    }

    [TestMethod]
    public void NewScene_HoldsTheExcavatorAsAWorldEntity_AndRunsItsSystemsInPhaseOrder()
    {
        var scene = new GameScene();

        Assert.AreSame(scene.Excavator, scene.World.Get<Excavator>(scene.MachineId));
        Assert.AreEqual(new EntityId(1), scene.MachineId);
        Assert.HasCount(1, scene.World.Entities);
        CollectionAssert.AreEqual(
            new[] { SystemPhase.Input, SystemPhase.Machine, SystemPhase.Soil, SystemPhase.Soil, SystemPhase.Presentation, SystemPhase.Presentation },
            scene.World.Systems.Select(system => system.Phase).ToArray());
    }

    [TestMethod]
    public void NewScene_AnnouncesTheFirstMachine_AtTheEndOfTheFirstTick()
    {
        var scene = new GameScene();
        var log = Listen(scene.World);
        long tick = 0;

        Step(scene, ref tick, ControlInput.None);

        CollectionAssert.AreEqual(new[] { new MachineSpawned(new EntityId(1), "tracked", "bucket").ToString() }, log);
        Assert.AreEqual(new EventRecord(0, nameof(MachineSpawned)), scene.World.Events.GetRecent().Single());
    }

    [TestMethod]
    public void TryRespawn_ReplacesTheMachineEntity_AndRaisesMachineSpawned()
    {
        var scene = new GameScene();
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        var log = Listen(scene.World);
        var oldId = scene.MachineId;

        Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection("wheeled", "ditch-bucket"), out _));
        Step(scene, ref tick, ControlInput.None);

        Assert.IsFalse(scene.World.Contains(oldId));
        Assert.AreEqual(new EntityId(2), scene.MachineId);
        Assert.AreSame(scene.Excavator, scene.World.Get<Excavator>(scene.MachineId));
        Assert.HasCount(1, scene.World.Entities);
        CollectionAssert.AreEqual(new[] { new MachineSpawned(new EntityId(2), "wheeled", "ditch-bucket").ToString() }, log);
    }

    [TestMethod]
    public void FailedRespawn_RaisesNothing()
    {
        var scene = new GameScene();
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        var log = Listen(scene.World);

        Assert.IsFalse(scene.TryRespawn(new ExcavatorSelection("hover", "bucket"), out _));
        Step(scene, ref tick, ControlInput.None);

        Assert.IsEmpty(log);
        Assert.AreEqual(new EntityId(1), scene.MachineId);
    }

    [TestMethod]
    public void ChangeToolControl_RaisesToolChanged()
    {
        var scene = new GameScene();
        var log = Listen(scene.World);
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        log.Clear();

        Step(scene, ref tick, ControlInput.None with { ChangeTool = true });

        CollectionAssert.AreEqual(new[] { new ToolChanged(scene.MachineId, "ditch-bucket").ToString() }, log);
        Assert.AreEqual(new EventRecord(1, nameof(ToolChanged)), scene.World.Events.GetRecent()[^1]);
    }

    [TestMethod]
    public void IgnoredToolChange_RaisesNothing()
    {
        var scene = new GameScene();
        long tick = 0;
        Step(scene, ref tick, RaiseBoom, 5);
        var log = Listen(scene.World);

        Step(scene, ref tick, RaiseBoom with { ChangeTool = true });

        Assert.IsEmpty(log, "A moving joint blocks the tool change.");
    }

    [TestMethod]
    public void RaisingTheBoomToItsLimit_RaisesJointLimitReachedOnce()
    {
        var scene = new GameScene();
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        var log = Listen(scene.World);

        Step(scene, ref tick, RaiseBoom, 600);

        var boom = scene.Excavator.Definition.GetJoint(JointKind.Boom);
        Assert.AreEqual(boom.MaxAngle, scene.Excavator.Joints.Boom);
        CollectionAssert.AreEqual(new[] { new JointLimitReached(scene.MachineId, JointKind.Boom, IsMaximum: true).ToString() }, log);
    }

    [TestMethod]
    public void LoweringTheBoomToItsLimit_RaisesJointLimitReachedAtTheMinimum()
    {
        // A bucket would stop at the soil long before the boom's limit; a tool that does not dig passes through.
        var scene = new GameScene(new PartsCatalog([BuiltInParts.Tracked], [new NonDiggingTool()], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick));
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        var log = Listen(scene.World);

        Step(scene, ref tick, LowerBoom, 600);

        CollectionAssert.AreEqual(new[] { new JointLimitReached(scene.MachineId, JointKind.Boom, IsMaximum: false).ToString() }, log);
    }

    [TestMethod]
    public void SwingingEndlessly_NeverRaisesJointLimitReached()
    {
        var scene = new GameScene();
        long tick = 0;
        Step(scene, ref tick, ControlInput.None);
        var log = Listen(scene.World);

        Step(scene, ref tick, new ControlInput(0, 0, 1, 0, 0, 0), 600);

        Assert.IsEmpty(log);
    }

    [TestMethod]
    public void Shell_RaisesGameStateChanged_ForEveryTransition_EvenWhileTheSimulationIsStopped()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepSeconds, maxFrameSeconds: 1), scene: scene);
        var log = new List<GameStateChanged>();
        scene.World.Events.Subscribe((in GameStateChanged e) => log.Add(e));
        var time = 0.0;

        shell.Start();
        shell.OnFrame(time);
        CollectionAssert.AreEqual(new[] { new GameStateChanged(GameState.Boot, GameState.MainMenu) }, log, "Delivered at the end of the frame in the main menu.");

        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        shell.OnFrame(time += 1000.0 / 60);
        Assert.HasCount(2, log, "Delivered at the end of the first tick.");
        Assert.AreEqual(new GameStateChanged(GameState.MainMenu, GameState.Playing), log[1]);

        shell.OnFocusLost();
        shell.OnFrame(time + (1000.0 / 60));
        Assert.AreEqual(new GameStateChanged(GameState.Playing, GameState.Paused), log[^1]);

        var recent = shell.Snapshot().RecentEvents.Select(e => e.Type).ToArray();
        CollectionAssert.AreEqual(
            new[] { nameof(MachineSpawned), nameof(GameStateChanged), nameof(GameStateChanged), nameof(GameStateChanged) },
            recent,
            "The scene spawns its machine before the shell starts.");
    }

    [TestMethod]
    public void Snapshot_WithoutAScene_HasNoRecentEvents()
    {
        var shell = new GameShell(new GameScene(), new FakeGraphicsDevice());
        shell.Start();
        shell.OnFrame(0);

        Assert.IsEmpty(shell.Snapshot().RecentEvents);
    }

    [TestMethod]
    public void ReplayingAnInputScript_GivesTheSameWorldAndTheSameEventSequence()
    {
        static ControlInput[] Script()
        {
            var random = new Random(17);
            var script = new ControlInput[2400];
            var current = ControlInput.None;
            for (var i = 0; i < script.Length; i++)
            {
                if (i % 120 == 0)
                {
                    float Axis() => random.Next(-1, 2); // full deflection, so joints reach their limits
                    current = new ControlInput(Axis(), Axis(), Axis(), Axis(), Axis(), Axis());
                }

                // Every few seconds all joints rest for a moment, so a tool change can apply.
                var resting = i % 400 is >= 300 and < 340;
                script[i] = (resting ? ControlInput.None : current) with { ChangeTool = i % 400 == 330, ToggleCamera = random.Next(150) == 0 };
            }

            return script;
        }

        static (GameScene Scene, List<string> Events, EventRecord[] Recent) Play(ControlInput[] script)
        {
            var scene = new GameScene();
            var events = Listen(scene.World);
            long tick = 0;
            for (var i = 0; i < script.Length; i++)
            {
                if (i == 1000)
                {
                    Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection("wheeled", "bucket"), out _));
                }

                Step(scene, ref tick, script[i]);
            }

            return (scene, events, scene.World.Events.GetRecent());
        }

        var script = Script();
        var first = Play(script);
        var second = Play(script);

        Assert.IsTrue(first.Events.Exists(e => e.StartsWith(nameof(JointLimitReached), StringComparison.Ordinal)), "The script hits joint limits.");
        Assert.IsTrue(first.Events.Exists(e => e.StartsWith(nameof(ToolChanged), StringComparison.Ordinal)), "The script changes tools.");
        Assert.AreEqual(2, first.Events.Count(e => e.StartsWith(nameof(MachineSpawned), StringComparison.Ordinal)));
        CollectionAssert.AreEqual(first.Events, second.Events);
        CollectionAssert.AreEqual(first.Recent, second.Recent);
        CollectionAssert.AreEqual(first.Scene.World.Entities.Select(e => e.Id).ToArray(), second.Scene.World.Entities.Select(e => e.Id).ToArray());
        Assert.AreEqual(first.Scene.MachineId, second.Scene.MachineId);
        Assert.AreEqual(first.Scene.Excavator.Pose, second.Scene.Excavator.Pose);
        Assert.AreEqual(first.Scene.Excavator.Joints, second.Scene.Excavator.Joints);
        Assert.AreEqual(first.Scene.Excavator.Drive, second.Scene.Excavator.Drive);
        Assert.AreEqual(first.Scene.Excavator.JointSpeeds, second.Scene.Excavator.JointSpeeds);
        Assert.AreEqual(first.Scene.Excavator.Definition.Tool, second.Scene.Excavator.Definition.Tool);
        Assert.AreEqual(first.Scene.Camera, second.Scene.Camera);
        Assert.AreEqual(first.Scene.World.Controls, second.Scene.World.Controls);
    }
}
