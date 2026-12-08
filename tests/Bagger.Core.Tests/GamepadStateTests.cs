using System.Numerics;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GamepadStateTests
{
    [TestMethod]
    public void FromValues_Empty_IsDisconnected()
    {
        var state = GamepadState.FromValues([]);

        Assert.AreSame(GamepadState.Disconnected, state);
        Assert.IsFalse(state.IsConnected);
        Assert.AreEqual(Vector2.Zero, state.LeftStick);
    }

    [TestMethod]
    public void FromValues_ReadsAxesThenButtons()
    {
        double[] values = [0.1, -0.2, 0.3, -0.4, 1, 0, 0, 0, 0, 0, 0, 0.75];

        var state = GamepadState.FromValues(values);

        Assert.IsTrue(state.IsConnected);
        Assert.AreEqual(new Vector2(0.1f, -0.2f), state.LeftStick);
        Assert.AreEqual(new Vector2(0.3f, -0.4f), state.RightStick);
        Assert.IsTrue(state.IsDown(GamepadButton.A));
        Assert.AreEqual(0.75f, state.Button(GamepadButton.RightTrigger));
        Assert.AreEqual(0f, state.Button(GamepadButton.Home), "Missing buttons are up.");
    }

    [TestMethod]
    public void FromValues_ClampsValuesAndTreatsNaNAsZero()
    {
        double[] values = [2, double.NaN, -3, 0, 1.5, -1, double.NaN];

        var state = GamepadState.FromValues(values);

        Assert.AreEqual(new Vector2(1, 0), state.LeftStick);
        Assert.AreEqual(new Vector2(-1, 0), state.RightStick);
        Assert.AreEqual(1f, state.Button(GamepadButton.A));
        Assert.AreEqual(0f, state.Button(GamepadButton.B));
        Assert.AreEqual(0f, state.Button(GamepadButton.X));
    }

    [TestMethod]
    public void FromValues_FewerThanFourAxes_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => GamepadState.FromValues([0, 0]));
    }

    [TestMethod]
    public void IsDown_StartsAtHalfPressure()
    {
        var state = GamepadState.Create(buttonValues: [(GamepadButton.LeftTrigger, 0.49f), (GamepadButton.RightTrigger, 0.5f)]);

        Assert.IsFalse(state.IsDown(GamepadButton.LeftTrigger));
        Assert.IsTrue(state.IsDown(GamepadButton.RightTrigger));
    }

    [TestMethod]
    public void Idle_IsConnectedAtRest()
    {
        Assert.IsTrue(GamepadState.Idle.IsConnected);
        Assert.AreEqual(Vector2.Zero, GamepadState.Idle.RightStick);
        Assert.IsFalse(GamepadState.Idle.IsDown(GamepadButton.Start));
    }

    [TestMethod]
    public void WithButtons_PressesTheButtonsFully()
    {
        var state = GamepadState.WithButtons(GamepadButton.Y, GamepadButton.Start);

        Assert.AreEqual(1f, state.Button(GamepadButton.Y));
        Assert.AreEqual(1f, state.Button(GamepadButton.Start));
        Assert.AreEqual(0f, state.Button(GamepadButton.X));
    }
}
