using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class InputBufferTests
{
    [TestMethod]
    public void KeyDown_IsHeldAndPressedOnce()
    {
        var buffer = new InputBuffer();

        buffer.KeyDown("KeyW");
        var first = buffer.Consume();
        var second = buffer.Consume();

        Assert.IsTrue(first.IsHeld("KeyW"));
        Assert.IsTrue(first.WasPressed("KeyW"));
        Assert.IsTrue(second.IsHeld("KeyW"));
        Assert.IsFalse(second.WasPressed("KeyW"));
    }

    [TestMethod]
    public void KeyDown_AutoRepeatDoesNotRetrigger()
    {
        var buffer = new InputBuffer();
        buffer.KeyDown("Space");
        buffer.Consume();

        buffer.KeyDown("Space");

        Assert.IsFalse(buffer.Consume().WasPressed("Space"));
    }

    [TestMethod]
    public void KeyUp_ReleasesKey()
    {
        var buffer = new InputBuffer();
        buffer.KeyDown("KeyA");

        buffer.KeyUp("KeyA");

        Assert.IsFalse(buffer.Consume().IsHeld("KeyA"));
        Assert.IsEmpty(buffer.Held);
    }

    [TestMethod]
    public void TapWithinOneStep_IsStillReportedAsPressed()
    {
        var buffer = new InputBuffer();

        buffer.KeyDown("Enter");
        buffer.KeyUp("Enter");
        var state = buffer.Consume();

        Assert.IsTrue(state.WasPressed("Enter"));
        Assert.IsFalse(state.IsHeld("Enter"));
    }

    [TestMethod]
    public void Clear_ReleasesEverything()
    {
        var buffer = new InputBuffer();
        buffer.KeyDown("KeyA");
        buffer.KeyDown("KeyD");

        buffer.Clear();
        var state = buffer.Consume();

        Assert.IsEmpty(state.Held);
        Assert.IsEmpty(state.Pressed);
    }

    [TestMethod]
    public void Consume_ReturnsIndependentSnapshot()
    {
        var buffer = new InputBuffer();
        buffer.KeyDown("KeyA");
        var state = buffer.Consume();

        buffer.KeyUp("KeyA");

        Assert.IsTrue(state.IsHeld("KeyA"));
    }

    [TestMethod]
    public void Codes_AreCaseSensitive()
    {
        var buffer = new InputBuffer();

        buffer.KeyDown("KeyA");

        Assert.IsFalse(buffer.Consume().IsHeld("keya"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void InvalidCodes_Throw(string? code)
    {
        var buffer = new InputBuffer();

        Assert.Throws<ArgumentException>(() => buffer.KeyDown(code!));
        Assert.Throws<ArgumentException>(() => buffer.KeyUp(code!));
    }

    [TestMethod]
    public void None_HasNoKeys()
    {
        Assert.IsEmpty(InputState.None.Held);
        Assert.IsEmpty(InputState.None.Pressed);
    }
}
