using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class UnitConversionTests
{
    private static readonly double[] Samples = [0, 1, -1, 0.7, 10, -123.456, 9876.54321, 1e6];

    private static IEnumerable<object[]> Pairs =>
    [
        ["inches", (Func<double, double>)UnitConversion.MetersToInches, (Func<double, double>)UnitConversion.InchesToMeters],
        ["feet", (Func<double, double>)UnitConversion.MetersToFeet, (Func<double, double>)UnitConversion.FeetToMeters],
        ["cubic yards", (Func<double, double>)UnitConversion.CubicMetersToCubicYards, (Func<double, double>)UnitConversion.CubicYardsToCubicMeters],
        ["km/h", (Func<double, double>)UnitConversion.MetersPerSecondToKmh, (Func<double, double>)UnitConversion.KmhToMetersPerSecond],
        ["mph", (Func<double, double>)UnitConversion.MetersPerSecondToMph, (Func<double, double>)UnitConversion.MphToMetersPerSecond],
        ["pounds", (Func<double, double>)UnitConversion.KilogramsToPounds, (Func<double, double>)UnitConversion.PoundsToKilograms],
        ["degrees", (Func<double, double>)UnitConversion.RadiansToDegrees, (Func<double, double>)UnitConversion.DegreesToRadians],
    ];

    [TestMethod]
    [DynamicData(nameof(Pairs))]
    public void Conversions_RoundTrip(string unit, Func<double, double> fromSi, Func<double, double> toSi)
    {
        foreach (var value in Samples)
        {
            Assert.AreEqual(value, toSi(fromSi(value)), 1e-12 * Math.Max(1, Math.Abs(value)), $"{unit}: {value}");
        }
    }

    [TestMethod]
    public void Conversions_MatchTheDefinitions()
    {
        Assert.AreEqual(12, UnitConversion.MetersToInches(0.3048), 1e-12);
        Assert.AreEqual(3, UnitConversion.MetersToFeet(0.9144), 1e-12);
        Assert.AreEqual(27 * 0.0283168465920, UnitConversion.CubicYardsToCubicMeters(1), 1e-12, "1 yd³ = 27 ft³");
        Assert.AreEqual(36, UnitConversion.MetersPerSecondToKmh(10), 1e-12);
        Assert.AreEqual(1609.344, UnitConversion.MphToMetersPerSecond(1) * 3600, 1e-9, "1 mph = 1 mile per hour");
        Assert.AreEqual(907.18474, UnitConversion.PoundsToKilograms(UnitConversion.PoundsPerUsTon), 1e-9, "1 US ton");
        Assert.AreEqual(180, UnitConversion.RadiansToDegrees(Math.PI), 1e-12);
    }
}
