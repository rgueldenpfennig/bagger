using System.Text.Json;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Localization;
using Bagger.Core.Simulation;
using Bagger.Core.States;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class EngineSnapshotJsonTests
{
    [TestMethod]
    public void Serialize_UsesCamelCaseContract()
    {
        var snapshot = new EngineSnapshot(3, 4, 800, 600, ["KeyW"], 2, 8204)
        {
            GameState = GameState.Paused,
            Screens = ["pause"],
            FocusedItem = "resume",
            ShowFrameRate = true,
            FramesPerSecond = 59.5,
            Language = "de",
            UnitSystem = UnitSystem.Imperial,
            Version = "0.2.0",
            KeyHelpVisible = true,
            ActiveInputDevice = InputDevice.Gamepad,
            GamepadConnected = true,
            GamepadStyle = GamepadStyle.PlayStation,
            TouchControlsVisible = true,
            TouchMode = TouchMode.Drive,
            PixelRatio = 1.5,
            Display = new DisplaySnapshot(FullscreenSupported: true, Fullscreen: true),
        };

        var json = EngineSnapshotJson.Serialize(snapshot);

        Assert.AreEqual(
            """{"tick":3,"frame":4,"width":800,"height":600,"heldKeys":["KeyW"],"drawCalls":2,"triangles":8204,"gameState":"Paused","screens":["pause"],"focusedItem":"resume","showFrameRate":true,"framesPerSecond":59.5,"language":"de","unitSystem":"Imperial","menuOpen":false,"excavator":null,"cameraMode":null,"camera":null,"shadow":null,"version":"0.2.0","level":null,"soilVolume":null,"toolFill":null,"toolCapacity":null,"toolDepth":null,"isCutting":false,"digResistance":null,"chunksRebuiltLastFrame":0,"recentEvents":[],"keyHelpVisible":true,"audio":{"state":"Unavailable","oneShotsPlayed":0,"outputLevel":0,"masterVolume":80,"effectsVolume":100,"muted":false,"masterGain":0.64},"activeInputDevice":"Gamepad","gamepadConnected":true,"gamepadStyle":"PlayStation","touchControlsVisible":true,"touchMode":"drive","pixelRatio":1.5,"display":{"fullscreenSupported":true,"fullscreen":true}}""",
            json);
    }

    [TestMethod]
    public void Serialize_WithoutScreens_HasEmptyListAndNullFocus()
    {
        var json = EngineSnapshotJson.Serialize(new EngineSnapshot(0, 0, 1, 1, [], 0, 0));

        Assert.EndsWith(""","gameState":"Boot","screens":[],"focusedItem":null,"showFrameRate":false,"framesPerSecond":0,"language":"en","unitSystem":"Metric","menuOpen":false,"excavator":null,"cameraMode":null,"camera":null,"shadow":null,"version":"0.0.0-dev","level":null,"soilVolume":null,"toolFill":null,"toolCapacity":null,"toolDepth":null,"isCutting":false,"digResistance":null,"chunksRebuiltLastFrame":0,"recentEvents":[],"keyHelpVisible":false,"audio":{"state":"Unavailable","oneShotsPlayed":0,"outputLevel":0,"masterVolume":80,"effectsVolume":100,"muted":false,"masterGain":0.64},"activeInputDevice":"Keyboard","gamepadConnected":false,"gamepadStyle":"Standard","touchControlsVisible":false,"touchMode":"work","pixelRatio":1,"display":{"fullscreenSupported":false,"fullscreen":false}}""", json);
    }

    [TestMethod]
    public void Deserialize_RoundTrips()
    {
        var original = new EngineSnapshot(10, 12, 1024, 768, ["ArrowUp", "Space"], 3, 99)
        {
            GameState = GameState.MainMenu,
            Screens = ["main-menu"],
            FocusedItem = "free-play",
            ShowFrameRate = true,
            FramesPerSecond = 30,
            Language = "de",
            UnitSystem = UnitSystem.Imperial,
            Version = "0.3.0-dev+abc1234",
        };

        var copy = EngineSnapshotJson.Deserialize(EngineSnapshotJson.Serialize(original));

        Assert.AreEqual(original.Tick, copy.Tick);
        Assert.AreEqual(original.Frame, copy.Frame);
        Assert.AreEqual(original.Width, copy.Width);
        Assert.AreEqual(original.Height, copy.Height);
        CollectionAssert.AreEqual(original.HeldKeys.ToArray(), copy.HeldKeys.ToArray());
        Assert.AreEqual(original.DrawCalls, copy.DrawCalls);
        Assert.AreEqual(original.Triangles, copy.Triangles);
        Assert.AreEqual(original.GameState, copy.GameState);
        CollectionAssert.AreEqual(original.Screens.ToArray(), copy.Screens.ToArray());
        Assert.AreEqual(original.FocusedItem, copy.FocusedItem);
        Assert.AreEqual(original.ShowFrameRate, copy.ShowFrameRate);
        Assert.AreEqual(original.FramesPerSecond, copy.FramesPerSecond);
        Assert.AreEqual(original.Language, copy.Language);
        Assert.AreEqual(original.UnitSystem, copy.UnitSystem);
        Assert.AreEqual(original.Version, copy.Version);
    }

    [TestMethod]
    public void Deserialize_RejectsNullLiteral()
    {
        Assert.ThrowsExactly<JsonException>(() => EngineSnapshotJson.Deserialize("null"));
    }

    [TestMethod]
    public void Serialize_IncludesMenuStateExcavatorAndCamera()
    {
        var snapshot = new EngineSnapshot(0, 0, 1, 1, [], 0, 0)
        {
            MenuOpen = true,
            Excavator = new ExcavatorSnapshot("wheeled", "ditch-bucket", new Point3(1, 0, 2), 0.5f, new JointAngles(0, 0.25f, -2, -1), new Point3(4, 1, 0), 3)
            {
                Speed = -1.5f,
                Velocity = new Point3(-1, 0, 0.5f),
                Pitch = 0.25f,
                Roll = -0.125f,
            },
            CameraMode = CameraMode.Cab,
        };

        var json = EngineSnapshotJson.Serialize(snapshot);
        var copy = EngineSnapshotJson.Deserialize(json);

        Assert.EndsWith(
            ""","menuOpen":true,"excavator":{"undercarriage":"wheeled","tool":"ditch-bucket","position":{"x":1,"y":0,"z":2},"heading":0.5,"joints":{"swing":0,"boom":0.25,"stick":-2,"tool":-1},"toolTip":{"x":4,"y":1,"z":0},"spawnCount":3,"speed":-1.5,"velocity":{"x":-1,"y":0,"z":0.5},"pitch":0.25,"roll":-0.125},"cameraMode":"Cab","camera":null,"shadow":null,"version":"0.0.0-dev","level":null,"soilVolume":null,"toolFill":null,"toolCapacity":null,"toolDepth":null,"isCutting":false,"digResistance":null,"chunksRebuiltLastFrame":0,"recentEvents":[],"keyHelpVisible":false,"audio":{"state":"Unavailable","oneShotsPlayed":0,"outputLevel":0,"masterVolume":80,"effectsVolume":100,"muted":false,"masterGain":0.64},"activeInputDevice":"Keyboard","gamepadConnected":false,"gamepadStyle":"Standard","touchControlsVisible":false,"touchMode":"work","pixelRatio":1,"display":{"fullscreenSupported":false,"fullscreen":false}}""",
            json);
        Assert.IsTrue(copy.MenuOpen);
        Assert.AreEqual(CameraMode.Cab, copy.CameraMode);
        Assert.AreEqual(snapshot.Excavator, copy.Excavator);
    }

    [TestMethod]
    public void Serialize_IncludesTheCameraAndTheShadowMap()
    {
        var snapshot = new EngineSnapshot(0, 0, 1, 1, [], 0, 0)
        {
            Camera = new CameraSnapshot(new Point3(-10, 6, -4), new Point3(1, 1.5f, 0), 0.5f, 0.1f, 200),
            Shadow = new ShadowSnapshot(1024, 10.5f),
        };

        var json = EngineSnapshotJson.Serialize(snapshot);
        var copy = EngineSnapshotJson.Deserialize(json);

        Assert.Contains("\"camera\":{\"position\":{\"x\":-10,\"y\":6,\"z\":-4},\"target\":{\"x\":1,\"y\":1.5,\"z\":0},\"fieldOfViewY\":0.5,\"nearPlane\":0.1,\"farPlane\":200},\"shadow\":{\"resolution\":1024,\"size\":10.5},", json);
        Assert.AreEqual(snapshot.Camera, copy.Camera);
        Assert.AreEqual(snapshot.Shadow, copy.Shadow);
    }

    [TestMethod]
    public void Serialize_IncludesLevelSoilVolumeAndRebuiltChunks()
    {
        var snapshot = new EngineSnapshot(0, 0, 1, 1, [], 0, 0) { Level = "test-pit", SoilVolume = 16384.5, ChunksRebuiltLastFrame = 3 };

        var json = EngineSnapshotJson.Serialize(snapshot);
        var copy = EngineSnapshotJson.Deserialize(json);

        Assert.Contains("\"level\":\"test-pit\",\"soilVolume\":16384.5,\"toolFill\":null,\"toolCapacity\":null,\"toolDepth\":null,\"isCutting\":false,\"digResistance\":null,\"chunksRebuiltLastFrame\":3,", json);
        Assert.AreEqual("test-pit", copy.Level);
        Assert.AreEqual(16384.5, copy.SoilVolume);
        Assert.AreEqual(3, copy.ChunksRebuiltLastFrame);
    }

    [TestMethod]
    public void Serialize_IncludesTheToolFillCapacityDepthCuttingAndDigResistance()
    {
        var snapshot = new EngineSnapshot(0, 0, 1, 1, [], 0, 0) { ToolFill = 0.25, ToolCapacity = 0.7, ToolDepth = 0.125f, IsCutting = true, DigResistance = 0.5f };

        var json = EngineSnapshotJson.Serialize(snapshot);
        var copy = EngineSnapshotJson.Deserialize(json);

        Assert.Contains("\"toolFill\":0.25,\"toolCapacity\":0.7,\"toolDepth\":0.125,\"isCutting\":true,\"digResistance\":0.5,", json);
        Assert.AreEqual(0.25, copy.ToolFill);
        Assert.AreEqual(0.125f, copy.ToolDepth);
        Assert.AreEqual(0.7, copy.ToolCapacity);
        Assert.IsTrue(copy.IsCutting);
        Assert.AreEqual(0.5f, copy.DigResistance);
    }

    [TestMethod]
    public void Serialize_IncludesRecentEventsAsTickAndType()
    {
        var snapshot = new EngineSnapshot(0, 0, 1, 1, [], 0, 0)
        {
            RecentEvents = [new EventRecord(0, "MachineSpawned"), new EventRecord(42, "ToolChanged")],
        };

        var json = EngineSnapshotJson.Serialize(snapshot);
        var copy = EngineSnapshotJson.Deserialize(json);

        Assert.EndsWith(""","recentEvents":[{"tick":0,"type":"MachineSpawned"},{"tick":42,"type":"ToolChanged"}],"keyHelpVisible":false,"audio":{"state":"Unavailable","oneShotsPlayed":0,"outputLevel":0,"masterVolume":80,"effectsVolume":100,"muted":false,"masterGain":0.64},"activeInputDevice":"Keyboard","gamepadConnected":false,"gamepadStyle":"Standard","touchControlsVisible":false,"touchMode":"work","pixelRatio":1,"display":{"fullscreenSupported":false,"fullscreen":false}}""", json);
        CollectionAssert.AreEqual(snapshot.RecentEvents.ToArray(), copy.RecentEvents.ToArray());
    }
}
