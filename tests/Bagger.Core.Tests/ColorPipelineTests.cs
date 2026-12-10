using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ColorPipelineTests
{
    private const float Tolerance = 1e-5f;

    [TestMethod]
    public void SrgbToLinear_KnownPointsOfTheCurve()
    {
        Assert.AreEqual(0f, ColorSpace.SrgbToLinear(0f));
        Assert.AreEqual(1f, ColorSpace.SrgbToLinear(1f), Tolerance);
        Assert.AreEqual(0.04045f / 12.92f, ColorSpace.SrgbToLinear(ColorSpace.SrgbKnee), 1e-7f, "The knee is on the straight segment.");
        Assert.AreEqual(ColorSpace.LinearKnee, ColorSpace.SrgbToLinear(ColorSpace.SrgbKnee), 1e-7f);
        Assert.AreEqual(0.214041f, ColorSpace.SrgbToLinear(0.5f), Tolerance, "Mid gray.");
        Assert.AreEqual(0.02f / 12.92f, ColorSpace.SrgbToLinear(0.02f), 1e-7f, "Linear below the knee.");
    }

    [TestMethod]
    public void SrgbToLinear_BothSegmentsMeetAtTheKnee()
    {
        var below = ColorSpace.SrgbToLinear(ColorSpace.SrgbKnee - 1e-6f);
        var above = ColorSpace.SrgbToLinear(ColorSpace.SrgbKnee + 1e-6f);

        Assert.AreEqual(below, above, 1e-6f);
    }

    [TestMethod]
    public void LinearToSrgb_KnownPointsOfTheCurve()
    {
        Assert.AreEqual(0f, ColorSpace.LinearToSrgb(0f));
        Assert.AreEqual(1f, ColorSpace.LinearToSrgb(1f), Tolerance);
        Assert.AreEqual(ColorSpace.SrgbKnee, ColorSpace.LinearToSrgb(ColorSpace.LinearKnee), 1e-6f);
        Assert.AreEqual(0.5f, ColorSpace.LinearToSrgb(0.214041f), Tolerance);
    }

    [TestMethod]
    public void SrgbAndLinear_RoundTripEveryByteValue()
    {
        for (var i = 0; i <= 255; i++)
        {
            var srgb = i / 255f;
            Assert.AreEqual(srgb, ColorSpace.LinearToSrgb(ColorSpace.SrgbToLinear(srgb)), Tolerance, $"Byte {i}");
        }
    }

    [TestMethod]
    public void ColorSpace_ClampsToTheUnitRange()
    {
        Assert.AreEqual(0f, ColorSpace.SrgbToLinear(-0.5f));
        Assert.AreEqual(1f, ColorSpace.SrgbToLinear(2f), Tolerance);
        Assert.AreEqual(0f, ColorSpace.LinearToSrgb(-0.5f));
        Assert.AreEqual(1f, ColorSpace.LinearToSrgb(4f), Tolerance);
    }

    [TestMethod]
    public void ColorSpace_VectorsConvertChannelByChannel()
    {
        var srgb = new Vector3(0f, 0.5f, 1f);

        var linear = ColorSpace.SrgbToLinear(srgb);

        AssertClose(new Vector3(0f, 0.214041f, 1f), linear);
        AssertClose(srgb, ColorSpace.LinearToSrgb(linear));
    }

    [TestMethod]
    public void SrgbColor_KeepsTheSrgbValueAndConvertsOnce()
    {
        var color = new SrgbColor(0.95f, 0.72f, 0.1f);

        Assert.AreEqual(new Vector3(0.95f, 0.72f, 0.1f), color.Srgb);
        Assert.AreEqual(ColorSpace.SrgbToLinear(color.Srgb), color.Linear);
    }

    [TestMethod]
    public void ToneMap_MapsZeroToZero()
    {
        Assert.AreEqual(Vector3.Zero, ColorPipeline.ToneMap(Vector3.Zero));
        Assert.AreEqual(Vector3.Zero, ColorPipeline.ToneMap(new Vector3(-1f)), "Negative light is no light.");
    }

    [TestMethod]
    public void ToneMap_IsMonotonicAndSaturatesBelowOne()
    {
        var previous = -1f;
        for (var i = 0; i <= 2000; i++)
        {
            var x = i * 0.01f; // 0 .. 20
            var y = ColorPipeline.ToneMap(new Vector3(x)).X;
            Assert.IsGreaterThan(previous, y, $"Increasing at {x}.");
            Assert.IsLessThan(1f, y, $"Below 1 at {x}.");
            previous = y;
        }

        Assert.IsLessThan(1f, ColorPipeline.ToneMap(new Vector3(1000f)).X);
        Assert.IsGreaterThan(0.999f, ColorPipeline.ToneMap(new Vector3(1000f)).X, "Approaches 1.");
    }

    [TestMethod]
    public void ToneMap_KeepsColorsBelowTheShoulderUnchanged()
    {
        var color = new Vector3(0.7f, 0.3f, 0.1f);

        Assert.AreEqual(color, ColorPipeline.ToneMap(color));
        Assert.AreEqual(ColorPipeline.StartCompression, ColorPipeline.ToneMap(new Vector3(ColorPipeline.StartCompression)).X, Tolerance, "Continuous at the shoulder.");
    }

    [TestMethod]
    public void ToneMap_CompressesHighlightsAndPullsThemTowardWhite()
    {
        var mapped = ColorPipeline.ToneMap(new Vector3(2f, 1f, 0.5f));

        Assert.IsLessThan(1f, mapped.X, "The brightest channel no longer clips.");
        Assert.IsGreaterThan(0.5f / 2f, mapped.Z / mapped.X, "Desaturated toward white.");
        Assert.IsTrue(mapped.X > mapped.Y && mapped.Y > mapped.Z, "The channel order (hue) stays.");
    }

    [TestMethod]
    public void ToDisplay_ReferenceValues()
    {
        // Reference values from an independent implementation of the operator and the sRGB curve.
        AssertClose(Vector3.Zero, ColorPipeline.ToDisplay(Vector3.Zero));
        AssertClose(new Vector3(0.735357f, 0.537099f, 0.349190f), ColorPipeline.ToDisplay(new Vector3(0.5f, 0.25f, 0.1f)));
        AssertClose(new Vector3(0.945277f), ColorPipeline.ToDisplay(Vector3.One));
        AssertClose(new Vector3(0.982694f, 0.764459f, 0.615928f), ColorPipeline.ToDisplay(new Vector3(2f, 1f, 0.5f)));
        AssertClose(new Vector3(0.992689f), ColorPipeline.ToDisplay(new Vector3(4f)));
    }

    [TestMethod]
    public void ToDisplay_ShowsAnSrgbColorBelowTheShoulderAsItWasWritten()
    {
        var sky = new SrgbColor(0.53f, 0.71f, 0.88f);

        AssertClose(sky.Srgb, ColorPipeline.ToDisplay(sky.Linear));
    }

    [TestMethod]
    public void ToDisplay_KeepsAlpha()
    {
        var display = ColorPipeline.ToDisplay(new Vector4(0.5f, 0.25f, 0.1f, 0.3f));

        AssertClose(ColorPipeline.ToDisplay(new Vector3(0.5f, 0.25f, 0.1f)), new Vector3(display.X, display.Y, display.Z));
        Assert.AreEqual(0.3f, display.W);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual) =>
        Assert.IsLessThan(Tolerance * 2, Vector3.Distance(expected, actual), $"Expected {expected}, got {actual}.");
}
