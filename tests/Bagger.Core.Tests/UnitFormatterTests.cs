using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class UnitFormatterTests
{
    private static UnitFormatter Formatter(UnitSystem system, string language = "en") =>
        new Localizer(language, system).Units;

    // "_" in expected texts stands for the no-break space between number and unit.
    private static void AssertFormat(string expected, string actual) =>
        Assert.AreEqual(expected.Replace('_', UnitFormatter.NoBreakSpace), actual);

    [TestMethod]
    [DataRow(0.0, "0_cm")]
    [DataRow(0.004, "0_cm")]
    [DataRow(-0.004, "0_cm")]
    [DataRow(0.7, "70_cm")]
    [DataRow(0.994, "99_cm")]
    [DataRow(0.995, "1.00_m")]
    [DataRow(1.25, "1.25_m")]
    [DataRow(-2.5, "-2.50_m")]
    [DataRow(9.999, "10.0_m")]
    [DataRow(10.0, "10.0_m")]
    [DataRow(42.04, "42.0_m")]
    [DataRow(99.95, "100_m")]
    [DataRow(1234.5, "1,235_m")]
    public void Length_Metric(double meters, string expected)
    {
        AssertFormat(expected, Formatter(UnitSystem.Metric).Length(meters));
    }

    [TestMethod]
    [DataRow(0.0, "0_in")]
    [DataRow(-0.001, "0_in")]
    [DataRow(0.1, "4_in")]
    [DataRow(0.29, "11_in")]
    [DataRow(0.2985, "1_ft")]
    [DataRow(0.3048, "1_ft")]
    [DataRow(1.0, "3_ft 3_in")]
    [DataRow(10.0, "32_ft 10_in")]
    [DataRow(-10.0, "-32_ft 10_in")]
    [DataRow(30.47, "100_ft")]
    [DataRow(1000.0, "3,281_ft")]
    public void Length_Imperial(double meters, string expected)
    {
        AssertFormat(expected, Formatter(UnitSystem.Imperial).Length(meters));
    }

    [TestMethod]
    [DataRow(UnitSystem.Metric, 0.0, "0.0_m³")]
    [DataRow(UnitSystem.Metric, 0.7, "0.7_m³")]
    [DataRow(UnitSystem.Metric, -0.7, "-0.7_m³")]
    [DataRow(UnitSystem.Metric, 99.96, "100_m³")]
    [DataRow(UnitSystem.Metric, 1500.0, "1,500_m³")]
    [DataRow(UnitSystem.Imperial, 0.0, "0.0_yd³")]
    [DataRow(UnitSystem.Imperial, 0.7, "0.9_yd³")]
    [DataRow(UnitSystem.Imperial, 10.0, "13.1_yd³")]
    [DataRow(UnitSystem.Imperial, 150.0, "196_yd³")]
    public void Volume(UnitSystem system, double cubicMeters, string expected)
    {
        AssertFormat(expected, Formatter(system).Volume(cubicMeters));
    }

    [TestMethod]
    [DataRow(UnitSystem.Metric, 0.0, "0.0_km/h")]
    [DataRow(UnitSystem.Metric, 5.5 / 3.6, "5.5_km/h")]
    [DataRow(UnitSystem.Metric, 2.77, "10_km/h")]
    [DataRow(UnitSystem.Metric, 10.0, "36_km/h")]
    [DataRow(UnitSystem.Metric, -1.0, "-3.6_km/h")]
    [DataRow(UnitSystem.Imperial, 5.5 / 3.6, "3.4_mph")]
    [DataRow(UnitSystem.Imperial, 10.0, "22_mph")]
    [DataRow(UnitSystem.Imperial, 1000.0, "2,237_mph")]
    public void Speed(UnitSystem system, double metersPerSecond, string expected)
    {
        AssertFormat(expected, Formatter(system).Speed(metersPerSecond));
    }

    [TestMethod]
    [DataRow(UnitSystem.Metric, 0.0, "0_kg")]
    [DataRow(UnitSystem.Metric, 850.0, "850_kg")]
    [DataRow(UnitSystem.Metric, 999.4, "999_kg")]
    [DataRow(UnitSystem.Metric, 999.5, "1.0_t")]
    [DataRow(UnitSystem.Metric, 21500.0, "21.5_t")]
    [DataRow(UnitSystem.Metric, -21500.0, "-21.5_t")]
    [DataRow(UnitSystem.Metric, 150000.0, "150_t")]
    [DataRow(UnitSystem.Imperial, 0.0, "0_lb")]
    [DataRow(UnitSystem.Imperial, 850.0, "1,874_lb")]
    [DataRow(UnitSystem.Imperial, 907.18474, "1.0_tn")]
    [DataRow(UnitSystem.Imperial, 21500.0, "23.7_tn")]
    [DataRow(UnitSystem.Imperial, 150000.0, "165_tn")]
    public void Mass(UnitSystem system, double kilograms, string expected)
    {
        AssertFormat(expected, Formatter(system).Mass(kilograms));
    }

    [TestMethod]
    [DataRow(UnitSystem.Metric, 0.0, "0°")]
    [DataRow(UnitSystem.Metric, Math.PI / 4, "45°")]
    [DataRow(UnitSystem.Imperial, Math.PI / 4, "45°")]
    [DataRow(UnitSystem.Metric, -Math.PI / 6, "-30°")]
    [DataRow(UnitSystem.Metric, -0.001, "0°")]
    [DataRow(UnitSystem.Metric, 100.0, "5,730°")]
    public void Angle(UnitSystem system, double radians, string expected)
    {
        AssertFormat(expected, Formatter(system).Angle(radians));
    }

    [TestMethod]
    public void German_UsesDecimalCommaAndDotGroups()
    {
        var metric = Formatter(UnitSystem.Metric, "de");
        var imperial = Formatter(UnitSystem.Imperial, "de");

        AssertFormat("1,25_m", metric.Length(1.25));
        AssertFormat("0,7_m³", metric.Volume(0.7));
        AssertFormat("21,5_t", metric.Mass(21500));
        AssertFormat("1.235_m", metric.Length(1234.5));
        AssertFormat("0,9_yd³", imperial.Volume(0.7));
        AssertFormat("32_ft 10_in", imperial.Length(10));
        AssertFormat("5.730°", metric.Angle(100));
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void AllQuantities_RejectNonFiniteValues(double value)
    {
        var units = Formatter(UnitSystem.Metric);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => units.Length(value));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => units.Volume(value));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => units.Speed(value));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => units.Mass(value));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => units.Angle(value));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidArguments()
    {
        var numbers = new NumberFormatter(".", ",");

        Assert.ThrowsExactly<ArgumentNullException>(() => new UnitFormatter(null!, UnitSystem.Metric));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new UnitFormatter(numbers, (UnitSystem)7));
    }

    [TestMethod]
    public void Localizer_CombinesLanguageAndUnitSystem()
    {
        var localizer = new Localizer("DE", UnitSystem.Imperial);

        Assert.AreEqual("de", localizer.Language);
        Assert.AreEqual(UnitSystem.Imperial, localizer.UnitSystem);
        Assert.AreEqual("Einstellungen", localizer.Text[TextKeys.SettingsTitle]);
        Assert.AreEqual("1,5", localizer.Numbers.Format(1.5, 1));
        Assert.ThrowsExactly<ArgumentException>(() => new Localizer("fr", UnitSystem.Metric));
    }
}
