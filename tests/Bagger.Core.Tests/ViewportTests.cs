using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ViewportTests
{
    [TestMethod]
    [DataRow(1.0, 1.0)]
    [DataRow(1.5, 1.5)]
    [DataRow(2.0, 2.0)]
    [DataRow(3.0, 2.0)]
    [DataRow(4.5, 2.0)]
    public void EffectivePixelRatio_IsCappedAtTwo(double device, double expected)
    {
        Assert.AreEqual(expected, PixelRatio.Effective(device));
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void EffectivePixelRatio_OfAnUnknownRatio_IsOne(double device)
    {
        Assert.AreEqual(1.0, PixelRatio.Effective(device));
    }

    [TestMethod]
    public void EffectivePixelRatio_UsesTheGivenCap()
    {
        Assert.AreEqual(1.5, PixelRatio.Effective(3, max: 1.5));
        Assert.AreEqual(0.5, PixelRatio.Effective(double.NaN, max: 0.5));
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void EffectivePixelRatio_RejectsAnInvalidCap(double max)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PixelRatio.Effective(2, max));
    }

    [TestMethod]
    public void NeedsRotation_OnlyForATouchScreenHeldUpright()
    {
        Assert.IsTrue(new Viewport(390, 844, 3, TouchScreen: true).NeedsRotation);
        Assert.IsFalse(new Viewport(844, 390, 3, TouchScreen: true).NeedsRotation, "Landscape.");
        Assert.IsFalse(new Viewport(390, 844, 1, TouchScreen: false).NeedsRotation, "A narrow desktop window.");
        Assert.IsFalse(new Viewport(500, 500, 2, TouchScreen: true).NeedsRotation, "Square is not portrait.");
    }
}
