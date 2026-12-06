using System.Text.Json;
using Bagger.Core.Diagnostics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class EngineSnapshotJsonTests
{
    [TestMethod]
    public void Serialize_UsesCamelCaseContract()
    {
        var json = EngineSnapshotJson.Serialize(new EngineSnapshot(3, 4, 800, 600, ["KeyW"], 2, 8204));

        Assert.AreEqual("""{"tick":3,"frame":4,"width":800,"height":600,"heldKeys":["KeyW"],"drawCalls":2,"triangles":8204}""", json);
    }

    [TestMethod]
    public void Deserialize_RoundTrips()
    {
        var original = new EngineSnapshot(10, 12, 1024, 768, ["ArrowUp", "Space"], 3, 99);

        var copy = EngineSnapshotJson.Deserialize(EngineSnapshotJson.Serialize(original));

        Assert.AreEqual(original.Tick, copy.Tick);
        Assert.AreEqual(original.Frame, copy.Frame);
        Assert.AreEqual(original.Width, copy.Width);
        Assert.AreEqual(original.Height, copy.Height);
        CollectionAssert.AreEqual(original.HeldKeys.ToArray(), copy.HeldKeys.ToArray());
        Assert.AreEqual(original.DrawCalls, copy.DrawCalls);
        Assert.AreEqual(original.Triangles, copy.Triangles);
    }

    [TestMethod]
    public void Deserialize_RejectsNullLiteral()
    {
        Assert.ThrowsExactly<JsonException>(() => EngineSnapshotJson.Deserialize("null"));
    }
}
