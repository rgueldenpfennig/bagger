using System.Numerics;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SceneControlsTests
{
    private const double StepSeconds = 1.0 / 60;
    private const double StepMs = 1000.0 / 60;

    private static InputState Keys(string[] held, params string[] pressed) =>
        new(new HashSet<string>(held.Concat(pressed)), new HashSet<string>(pressed));

    private static void Step(GameScene scene, InputState input, int ticks = 1)
    {
        for (var i = 0; i < ticks; i++)
        {
            scene.Update(new GameTime(i, StepSeconds), input);
        }
    }

    private static (GameShell Shell, GameScene Scene) CreatePlayingShell(KeyMap? keyMap = null)
    {
        var scene = new GameScene(keyMap: keyMap);
        var shell = new GameShell(scene, new FakeGraphicsDevice(), new FixedTimestep(StepSeconds, maxFrameSeconds: 1), scene: scene);
        shell.Start();
        shell.ActivateItem(GameShell.MainMenuScreenId, GameShell.FreePlayItemId);
        return (shell, scene);
    }

    // Runs the shell for whole simulation steps (each frame advances exactly one step).
    private static void RunFrames(GameShell shell, ref double timeMs, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            shell.OnFrame(timeMs);
            timeMs += StepMs;
        }
    }

    [TestMethod]
    public void HoldingKeyW_DrivesForward()
    {
        var scene = new GameScene();

        Step(scene, Keys(["KeyW"]), 60);

        Assert.IsGreaterThan(0.5f, scene.Excavator.Pose.Position.X);
        Assert.AreEqual(scene.Excavator.Drive.Speed, scene.Snapshot().Speed);
        Assert.AreEqual(Point3.From(scene.Excavator.Velocity), scene.Snapshot().Velocity);
    }

    [TestMethod]
    public void KeyC_TogglesTheCameraMode()
    {
        var scene = new GameScene();
        Assert.AreEqual(CameraMode.Chase, scene.CameraMode);

        Step(scene, Keys([], "KeyC"));
        Assert.AreEqual(CameraMode.Cab, scene.CameraMode);

        Step(scene, Keys(["KeyC"]), 10);
        Assert.AreEqual(CameraMode.Cab, scene.CameraMode, "Holding the key does not toggle again.");

        Step(scene, Keys([], "KeyC"));
        Assert.AreEqual(CameraMode.Chase, scene.CameraMode);
    }

    [TestMethod]
    public void ChaseCamera_FollowsTheDrivingExcavator()
    {
        var scene = new GameScene();
        var before = scene.Camera.Position;

        Step(scene, Keys(["KeyW"]), 180);

        var travelled = scene.Excavator.Pose.Position.X;
        var followed = scene.Camera.Position.X - before.X;
        Assert.IsGreaterThan(travelled * 0.8f, followed, "The camera keeps up.");
        Assert.IsLessThan(travelled, followed, "…with a little lag.");
    }

    [TestMethod]
    public void KeyT_CyclesTheInstalledToolsWithoutRespawn()
    {
        var scene = new GameScene();
        var excavator = scene.Excavator;

        Step(scene, Keys([], "KeyT"));
        Assert.AreSame(BuiltInParts.DitchBucket, scene.Excavator.Definition.Tool);

        Step(scene, Keys([], "KeyT"));
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool);
        Assert.AreSame(excavator, scene.Excavator);
        Assert.AreEqual(1, scene.SpawnCount);
    }

    [TestMethod]
    public void KeyT_IsIgnoredWhileAJointIsMoving()
    {
        var scene = new GameScene();
        Step(scene, Keys(["KeyI"]), 10);

        Step(scene, Keys(["KeyI"], "KeyT"));
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool, "Ignored while the boom rises.");

        Step(scene, InputState.None);
        Step(scene, Keys([], "KeyT"));
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool, "Ignored while the boom eases out.");

        Step(scene, InputState.None, 30);
        Step(scene, Keys([], "KeyT"));
        Assert.AreSame(BuiltInParts.DitchBucket, scene.Excavator.Definition.Tool, "Changes once every joint rests.");
    }

    [TestMethod]
    public void KeyT_WorksWhileDriving()
    {
        var scene = new GameScene();
        Step(scene, Keys(["KeyW"]), 10);

        Step(scene, Keys(["KeyW"], "KeyT"));

        Assert.AreSame(BuiltInParts.DitchBucket, scene.Excavator.Definition.Tool);
    }

    [TestMethod]
    public void InstalledTools_AreTheCatalogToolsThatFitTheCoupler()
    {
        var scene = new GameScene(PartsCatalogTests.CatalogWithMiniBucket());

        CollectionAssert.AreEqual(new ITool[] { BuiltInParts.Bucket, BuiltInParts.DitchBucket }, scene.InstalledTools.ToArray());
        Assert.IsTrue(scene.TryCycleTool());
        Assert.IsTrue(scene.TryCycleTool());
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool, "The mini bucket is skipped.");
    }

    [TestMethod]
    public void TryCycleTool_WithOneTool_DoesNothing()
    {
        var catalog = new PartsCatalog([BuiltInParts.Tracked], [BuiltInParts.Bucket], BuiltInParts.House, BuiltInParts.Boom, BuiltInParts.Stick);
        var scene = new GameScene(catalog);

        Assert.IsFalse(scene.TryCycleTool());
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool);
    }

    [TestMethod]
    public void TryCycleTool_FromAToolOutsideTheCatalog_PicksTheFirst()
    {
        var scene = new GameScene();
        scene.Excavator.ChangeTool(BuiltInParts.DitchBucket with { Id = "borrowed" });

        Assert.IsTrue(scene.TryCycleTool());

        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool);
    }

    [TestMethod]
    public void Respawn_PutsTheChaseCameraBehindTheNewExcavator()
    {
        var scene = new GameScene();
        Step(scene, Keys(["KeyW", "KeyA"]), 120);

        Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection("wheeled", "bucket"), out _));

        Assert.AreEqual(new ExcavatorCamera(scene.Excavator).Camera, scene.Camera);
    }

    [TestMethod]
    public void Shell_Snapshot_ReportsTheSoilAndRebuildsNoChunkWhileNothingChanges()
    {
        var (shell, scene) = CreatePlayingShell();
        var time = 0.0;
        RunFrames(shell, ref time, 1);
        Assert.AreEqual(64, shell.Snapshot().ChunksRebuiltLastFrame, "The first frame builds every chunk.");

        RunFrames(shell, ref time, 3);
        var snapshot = shell.Snapshot();

        Assert.AreEqual(0, snapshot.ChunksRebuiltLastFrame);
        Assert.AreEqual(64.0 * 64 * 4, snapshot.SoilVolume);
        Assert.AreEqual(scene.Soil.TotalVolume, snapshot.SoilVolume);
        Assert.AreEqual(0f, snapshot.Excavator!.Pitch);
        Assert.AreEqual(0f, snapshot.Excavator.Roll);
    }

    [TestMethod]
    public void Shell_WithoutAScene_HasNoSoil()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());

        Assert.IsNull(shell.Snapshot().SoilVolume);
        Assert.AreEqual(0, shell.Snapshot().ChunksRebuiltLastFrame);
    }

    [TestMethod]
    public void PlayArea_IsTheGroundPlane()
    {
        Assert.AreEqual(GameScene.GroundSize, GameScene.PlayArea.Size);
    }

    [TestMethod]
    public void ReplayingAnInputScript_GivesTheSamePoseBitForBit()
    {
        static ControlInput[] Script()
        {
            var random = new Random(4);
            var script = new ControlInput[1200];
            var current = ControlInput.None;
            for (var i = 0; i < script.Length; i++)
            {
                if (i % 20 == 0)
                {
                    float Axis() => random.Next(-2, 3) / 2f; // −1, −0.5, 0, 0.5 or 1
                    current = new ControlInput(Axis(), Axis(), Axis(), Axis(), Axis(), Axis());
                }

                script[i] = current with { ChangeTool = random.Next(100) == 0, ToggleCamera = random.Next(150) == 0 };
            }

            return script;
        }

        static GameScene Play(ControlInput[] script)
        {
            var scene = new GameScene();
            Assert.IsTrue(scene.TryRespawn(new ExcavatorSelection("wheeled", "bucket"), out _));
            for (var i = 0; i < script.Length; i++)
            {
                scene.Update(new GameTime(i, StepSeconds), script[i]);
            }

            return scene;
        }

        var script = Script();
        var first = Play(script);
        var second = Play(script);

        Assert.AreNotEqual(GameScene.SpawnPose, first.Excavator.Pose, "The script moves the machine.");
        Assert.AreEqual(first.Excavator.Pose, second.Excavator.Pose);
        Assert.AreEqual(first.Excavator.Joints, second.Excavator.Joints);
        Assert.AreEqual(first.Excavator.Drive, second.Excavator.Drive);
        Assert.AreEqual(first.Excavator.JointSpeeds, second.Excavator.JointSpeeds);
        Assert.AreEqual(first.Excavator.Definition.Tool, second.Excavator.Definition.Tool);
        Assert.AreEqual(first.Camera, second.Camera);
        Assert.AreEqual(first.CameraMode, second.CameraMode);
    }

    [TestMethod]
    public void Shell_IgnoresEveryVehicleActionWhileTheGarageIsOpen()
    {
        var (shell, scene) = CreatePlayingShell();
        var time = 0.0;
        RunFrames(shell, ref time, 2);
        Assert.IsTrue(shell.OpenGarage());
        var pose = scene.Excavator.Pose;
        var joints = scene.Excavator.Joints;
        var camera = scene.Camera;

        foreach (var key in new[] { "KeyW", "KeyA", "KeyQ", "KeyI", "KeyJ", "KeyU", "ArrowUp" })
        {
            shell.OnKey(key, isDown: true);
        }

        shell.OnKey("KeyT", isDown: true);
        shell.OnKey("KeyC", isDown: true);
        RunFrames(shell, ref time, 60);

        Assert.IsTrue(shell.IsGarageOpen);
        Assert.AreEqual(pose, scene.Excavator.Pose);
        Assert.AreEqual(joints, scene.Excavator.Joints);
        Assert.AreSame(BuiltInParts.Bucket, scene.Excavator.Definition.Tool);
        Assert.AreEqual(CameraMode.Chase, scene.CameraMode);
        Assert.AreEqual(camera, scene.Camera);
    }

    [TestMethod]
    public void Shell_DrivesTheSceneAndReportsSpeedAndCameraMode()
    {
        var (shell, scene) = CreatePlayingShell();
        var time = 0.0;
        RunFrames(shell, ref time, 1);

        shell.OnKey("KeyW", isDown: true);
        shell.OnKey("KeyC", isDown: true);
        RunFrames(shell, ref time, 30);

        var snapshot = shell.Snapshot();
        Assert.AreEqual(CameraMode.Cab, snapshot.CameraMode);
        Assert.IsGreaterThan(0f, snapshot.Excavator!.Speed);
        Assert.IsGreaterThan(0f, snapshot.Excavator.Velocity.X);
        Assert.AreEqual(scene.Excavator.Pose.Position.X, snapshot.Excavator.Position.X);
    }

    [TestMethod]
    public void Shell_UsesTheKeyMapForTheMenuKeys()
    {
        var keyMap = new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.Garage] = ["KeyG"],
            [ControlAction.Pause] = ["Backquote"],
        });
        var (shell, _) = CreatePlayingShell(keyMap);
        Assert.AreSame(keyMap, shell.KeyMap);

        Assert.IsFalse(shell.OnKey("KeyM", isDown: true), "KeyM is not bound here.");
        Assert.IsFalse(shell.IsGarageOpen);
        Assert.IsTrue(shell.OnKey("KeyG", isDown: true));
        Assert.IsTrue(shell.IsGarageOpen);
        shell.OnKey("KeyG", isDown: false);
        Assert.IsTrue(shell.OnKey("KeyG", isDown: true), "The garage key closes it again.");
        Assert.IsFalse(shell.IsGarageOpen);

        Assert.IsTrue(shell.OnKey("Backquote", isDown: true));
        Assert.AreEqual(GameShell.PauseScreenId, shell.Screens.Top?.Id);
    }

    [TestMethod]
    public void Shell_WithoutScene_UsesTheDefaultKeyMap()
    {
        var shell = new GameShell(new RecordingGame(), new FakeGraphicsDevice());

        Assert.AreSame(KeyMap.Default, shell.KeyMap);
        Assert.IsNull(shell.Snapshot().CameraMode);
    }

    [TestMethod]
    public void Scene_UsesTheGivenKeyMap()
    {
        var keyMap = new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.DriveForward] = ["ArrowUp"],
        });
        var scene = new GameScene(keyMap: keyMap);

        Step(scene, Keys(["KeyW"]), 30);
        Assert.AreEqual(Vector3.Zero, scene.Excavator.Pose.Position);

        Step(scene, Keys(["ArrowUp"]), 30);
        Assert.IsGreaterThan(0f, scene.Excavator.Pose.Position.X);
    }
}
