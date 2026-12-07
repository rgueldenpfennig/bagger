using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class LocaleDefaultsTests
{
    [TestMethod]
    [DataRow(new[] { "de-DE" }, "de")]
    [DataRow(new[] { "de" }, "de")]
    [DataRow(new[] { "DE-at" }, "de")]
    [DataRow(new[] { "de_CH" }, "de")]
    [DataRow(new[] { "de-DE", "en-US" }, "de")]
    [DataRow(new[] { "en-US", "de-DE" }, "en")]
    [DataRow(new[] { "fr-FR", "de-DE", "en" }, "de")]
    [DataRow(new[] { "fr-FR" }, "en")]
    [DataRow(new[] { "", " ", "de" }, "de")]
    [DataRow(new string[0], "en")]
    public void DetectLanguage_PicksTheFirstSupportedLanguage(string[] browserLanguages, string expected)
    {
        Assert.AreEqual(expected, LocaleDefaults.DetectLanguage(browserLanguages));
    }

    [TestMethod]
    public void DetectLanguage_SkipsNullEntries()
    {
        Assert.AreEqual("de", LocaleDefaults.DetectLanguage([null, "de-DE"]));
    }

    [TestMethod]
    [DataRow(new[] { "en-US" }, UnitSystem.Imperial)]
    [DataRow(new[] { "en-us" }, UnitSystem.Imperial)]
    [DataRow(new[] { "es-US" }, UnitSystem.Imperial)]
    [DataRow(new[] { "en-LR" }, UnitSystem.Imperial)]
    [DataRow(new[] { "my-MM" }, UnitSystem.Imperial)]
    [DataRow(new[] { "en-Latn-US" }, UnitSystem.Imperial)]
    [DataRow(new[] { "", "en-US" }, UnitSystem.Imperial)]
    [DataRow(new[] { "en-US", "de-DE" }, UnitSystem.Imperial)]
    [DataRow(new[] { "de-DE" }, UnitSystem.Metric)]
    [DataRow(new[] { "de-DE", "en-US" }, UnitSystem.Metric)]
    [DataRow(new[] { "en-GB" }, UnitSystem.Metric)]
    [DataRow(new[] { "en" }, UnitSystem.Metric)]
    [DataRow(new[] { "my" }, UnitSystem.Metric)]
    [DataRow(new[] { "es-419" }, UnitSystem.Metric)]
    [DataRow(new[] { "zh-Hant-TW" }, UnitSystem.Metric)]
    [DataRow(new string[0], UnitSystem.Metric)]
    public void DetectUnitSystem_UsesTheRegionOfTheFirstLocale(string[] browserLanguages, UnitSystem expected)
    {
        Assert.AreEqual(expected, LocaleDefaults.DetectUnitSystem(browserLanguages));
    }

    [TestMethod]
    [DataRow("de-DE", "DE")]
    [DataRow("zh-Hant-TW", "TW")]
    [DataRow("es-419", "419")]
    [DataRow("en_US", "US")]
    [DataRow("de", null)]
    [DataRow("sr-Latn", null)]
    [DataRow("de-1996", null)]
    [DataRow("x-a-b-US", null)]
    [DataRow("", null)]
    [DataRow(null, null)]
    public void Region_FindsTheRegionSubtag(string? tag, string? expected)
    {
        Assert.AreEqual(expected, LocaleDefaults.Region(tag));
    }

    [TestMethod]
    [DataRow("de-DE", "de")]
    [DataRow(" en ", "en")]
    [DataRow("", "")]
    [DataRow(null, "")]
    public void PrimarySubtag_IsTheLanguage(string? tag, string expected)
    {
        Assert.AreEqual(expected, LocaleDefaults.PrimarySubtag(tag));
    }

    [TestMethod]
    public void Detect_RejectsNullLists()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => LocaleDefaults.DetectLanguage(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => LocaleDefaults.DetectUnitSystem(null!));
    }
}
