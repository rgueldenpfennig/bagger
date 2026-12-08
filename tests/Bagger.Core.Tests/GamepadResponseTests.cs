using System.Numerics;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GamepadResponseTests
{
    private const float DeadZone = GamepadResponse.DefaultStickDeadZone;

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(0.1f, 0f)]
    [DataRow(0.1f, -0.1f)]
    [DataRow(0f, -0.15f)]
    public void RadialDeadZone_InsideTheDeadZone_IsZero(float x, float y)
    {
        Assert.AreEqual(Vector2.Zero, GamepadResponse.RadialDeadZone(new Vector2(x, y)));
    }

    [TestMethod]
    public void RadialDeadZone_JustOutsideTheEdge_IsAboutZero()
    {
        var result = GamepadResponse.RadialDeadZone(new Vector2(DeadZone + 0.001f, 0));

        Assert.IsGreaterThan(0f, result.X);
        Assert.IsLessThan(0.01f, result.X);
    }

    [TestMethod]
    [DataRow(1f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(0f, 1f)]
    [DataRow(0f, -1f)]
    public void RadialDeadZone_FullDeflection_IsPlusOrMinusOne(float x, float y)
    {
        Assert.AreEqual(new Vector2(x, y), GamepadResponse.RadialDeadZone(new Vector2(x, y)));
    }

    [TestMethod]
    public void RadialDeadZone_RescalesLinearlyFromTheEdge()
    {
        // Halfway between the edge (0.15) and full deflection gives half.
        var result = GamepadResponse.RadialDeadZone(new Vector2(0, -(DeadZone + 1f) / 2));

        Assert.AreEqual(-0.5f, result.Y, 1e-5f);
        Assert.AreEqual(0f, result.X);
    }

    [TestMethod]
    public void RadialDeadZone_KeepsTheDirection()
    {
        var stick = new Vector2(0.6f, -0.3f);

        var result = GamepadResponse.RadialDeadZone(stick);

        Assert.AreEqual(stick.X / stick.Y, result.X / result.Y, 1e-5f);
        Assert.IsLessThan(stick.Length(), result.Length());
    }

    [TestMethod]
    public void RadialDeadZone_BeyondTheCircle_StaysInRange()
    {
        // Square gates report corners beyond the unit circle.
        var result = GamepadResponse.RadialDeadZone(new Vector2(1f, 1f));

        Assert.AreEqual(1f, result.Length(), 1e-5f);
        Assert.IsLessThanOrEqualTo(1f, result.X);
    }

    [TestMethod]
    public void RadialDeadZone_NaN_IsZero()
    {
        Assert.AreEqual(Vector2.Zero, GamepadResponse.RadialDeadZone(new Vector2(float.NaN, 0)));
    }

    [TestMethod]
    public void RadialDeadZone_ZeroDeadZone_PassesValuesThrough()
    {
        Assert.AreEqual(0.3f, GamepadResponse.RadialDeadZone(new Vector2(0.3f, 0), deadZone: 0).X, 1e-6f);
    }

    [TestMethod]
    [DataRow(-0.1f)]
    [DataRow(1f)]
    [DataRow(float.NaN)]
    public void DeadZone_OutOfRange_Throws(float deadZone)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GamepadResponse.RadialDeadZone(Vector2.One, deadZone));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GamepadResponse.Trigger(1f, deadZone));
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(0.05f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(float.NaN, 0f)]
    [DataRow(1f, 1f)]
    [DataRow(2f, 1f)]
    [DataRow(0.525f, 0.5f)]
    public void Trigger_HasADeadZoneAndReachesFullTravel(float value, float expected)
    {
        Assert.AreEqual(expected, GamepadResponse.Trigger(value), 1e-5f);
    }
}
