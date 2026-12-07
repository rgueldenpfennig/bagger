using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class NumberFormatterTests
{
    private static readonly NumberFormatter English = NumberFormatter.For(Translations.For("en"));
    private static readonly NumberFormatter German = NumberFormatter.For(Translations.For("de"));

    [TestMethod]
    [DataRow(1.25, 2, "1.25", "1,25")]
    [DataRow(0.0, 0, "0", "0")]
    [DataRow(0.0, 2, "0.00", "0,00")]
    [DataRow(1234.5, 1, "1,234.5", "1.234,5")]
    [DataRow(1234567.891, 2, "1,234,567.89", "1.234.567,89")]
    [DataRow(-1234.5, 1, "-1,234.5", "-1.234,5")]
    [DataRow(1e15, 0, "1,000,000,000,000,000", "1.000.000.000.000.000")]
    [DataRow(999.96, 1, "1,000.0", "1.000,0")]
    public void Format_UsesTheLanguagesSeparators(double value, int decimals, string english, string german)
    {
        Assert.AreEqual(english, English.Format(value, decimals));
        Assert.AreEqual(german, German.Format(value, decimals));
    }

    [TestMethod]
    [DataRow(2.5, 0, "3")]
    [DataRow(-2.5, 0, "-3")]
    [DataRow(0.125, 2, "0.13")]
    [DataRow(0.05, 1, "0.1")]
    [DataRow(1.44, 1, "1.4")]
    public void Format_RoundsMidpointsAwayFromZero(double value, int decimals, string expected)
    {
        Assert.AreEqual(expected, English.Format(value, decimals));
    }

    [TestMethod]
    [DataRow(-0.04, 1, "0.0")]
    [DataRow(-0.0, 0, "0")]
    [DataRow(-0.4, 0, "0")]
    public void Format_ValuesRoundingToZero_HaveNoMinusSign(double value, int decimals, string expected)
    {
        Assert.AreEqual(expected, English.Format(value, decimals));
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void Format_RejectsNonFiniteValues(double value)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => English.Format(value, 1));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(NumberFormatter.MaxDecimals + 1)]
    public void Format_RejectsDecimalsOutOfRange(int decimals)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => English.Format(1, decimals));
    }

    [TestMethod]
    public void Constructor_RejectsMissingSeparators()
    {
        Assert.Throws<ArgumentException>(() => new NumberFormatter("", ","));
        Assert.ThrowsExactly<ArgumentNullException>(() => new NumberFormatter(".", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => NumberFormatter.For(null!));
    }

    [TestMethod]
    public void Constructor_AllowsNoGroupSeparator()
    {
        Assert.AreEqual("12345,6", new NumberFormatter(",", "").Format(12345.6, 1));
    }
}
