using System.Text.Json;
using Bagger.Core.Diagnostics;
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
        };

        var json = EngineSnapshotJson.Serialize(snapshot);

        Assert.AreEqual(
            """{"tick":3,"frame":4,"width":800,"height":600,"heldKeys":["KeyW"],"drawCalls":2,"triangles":8204,"gameState":"Paused","screens":["pause"],"focusedItem":"resume","showFrameRate":true,"framesPerSecond":59.5}""",
            json);
    }

    [TestMethod]
    public void Serialize_WithoutScreens_HasEmptyListAndNullFocus()
    {
        var json = EngineSnapshotJson.Serialize(new EngineSnapshot(0, 0, 1, 1, [], 0, 0));

        Assert.EndsWith(""","gameState":"Boot","screens":[],"focusedItem":null,"showFrameRate":false,"framesPerSecond":0}""", json);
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
    }

    [TestMethod]
    public void Deserialize_RejectsNullLiteral()
    {
        Assert.ThrowsExactly<JsonException>(() => EngineSnapshotJson.Deserialize("null"));
    }
}
