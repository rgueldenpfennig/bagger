using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed partial class TranslationsTests
{
    private static Translations English => Translations.For("en");

    private static IEnumerable<object[]> OtherLanguages =>
        Translations.SupportedLanguages.Where(language => language != Translations.FallbackLanguage).Select(language => new object[] { language });

    private static Translations Table(string language, Translations? fallback, params (string Key, string Text)[] entries) =>
        new(language, entries.ToDictionary(entry => entry.Key, entry => entry.Text), fallback);

    [TestMethod]
    public void SupportedLanguages_AreEnglishFirstThenGerman()
    {
        CollectionAssert.AreEqual(new[] { "en", "de" }, Translations.SupportedLanguages.ToArray());
    }

    [TestMethod]
    [DataRow("en", TextKeys.FreePlay, "Free play")]
    [DataRow("de", TextKeys.FreePlay, "Freies Spiel")]
    [DataRow("de", TextKeys.SettingsTitle, "Einstellungen")]
    [DataRow("de", TextKeys.LanguageName, "Deutsch")]
    public void Get_ReturnsTextOfTheLanguage(string language, string key, string expected)
    {
        var table = Translations.For(language);

        Assert.AreEqual(expected, table.Get(key));
        Assert.AreEqual(expected, table[key]);
        Assert.AreEqual(language, table.Language);
    }

    [TestMethod]
    public void For_IgnoresCaseAndRejectsUnsupportedLanguages()
    {
        Assert.AreSame(Translations.For("de"), Translations.For("DE"));
        Assert.ThrowsExactly<ArgumentException>(() => Translations.For("fr"));
        Assert.ThrowsExactly<ArgumentNullException>(() => Translations.For(null!));
    }

    [TestMethod]
    [DataRow("en", true)]
    [DataRow("De", true)]
    [DataRow("fr", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsSupported_KnowsTheTables(string? language, bool expected)
    {
        Assert.AreEqual(expected, Translations.IsSupported(language));
    }

    [TestMethod]
    public void Get_MissingKey_FallsBackToEnglish()
    {
        var english = Table("en", null, ("a", "A"), ("b", "B"));
        var german = Table("de", english, ("a", "A-de"));

        Assert.AreEqual("A-de", german["a"]);
        Assert.AreEqual("B", german["b"]);
    }

    [TestMethod]
    public void Get_KeyMissingEverywhere_ReturnsTheKey()
    {
        var german = Table("de", Table("en", null), ("a", "A-de"));

        Assert.AreEqual("no.such.key", german["no.such.key"]);
        Assert.AreEqual("no.such.key", English["no.such.key"]);
        Assert.ThrowsExactly<ArgumentNullException>(() => English.Get(null!));
    }

    [TestMethod]
    public void Format_ReplacesPlaceholders()
    {
        var table = Table("en", null, ("job.digTo", "Dig to {depth}"));

        Assert.AreEqual("Dig to 2.50 m", table.Format("job.digTo", ("depth", "2.50 m")));
    }

    [TestMethod]
    public void Format_UsesTheFallbackTemplate()
    {
        var german = Table("de", Table("en", null, ("job.digTo", "Dig to {depth}")));

        Assert.AreEqual("Dig to 3 ft", german.Format("job.digTo", ("depth", "3 ft")));
    }

    [TestMethod]
    [DataRow("No placeholders", "No placeholders")]
    [DataRow("{a} and {b}", "1 and 2")]
    [DataRow("{a}{a}{b}", "112")]
    [DataRow("{a} of {unknown}", "1 of {unknown}")]
    [DataRow("Empty {} stays", "Empty {} stays")]
    [DataRow("Unclosed {a", "Unclosed {a")]
    [DataRow("{a} then {b", "1 then {b")]
    [DataRow("Stray } brace {a}", "Stray } brace 1")]
    [DataRow("{c}", "{a}")]
    public void FormatTemplate_ReplacesKnownPlaceholdersOnly(string template, string expected)
    {
        var actual = Translations.FormatTemplate(template, ("a", "1"), ("b", "2"), ("c", "{a}"));

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void FormatTemplate_RejectsNullTemplate()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Translations.FormatTemplate(null!));
    }

    // The completeness test: no language may lack a key that English has, or have a key English lacks.
    [TestMethod]
    [DynamicData(nameof(OtherLanguages))]
    public void Table_HasExactlyTheEnglishKeys(string language)
    {
        var englishKeys = English.Keys.ToHashSet(StringComparer.Ordinal);
        var keys = Translations.For(language).Keys.ToHashSet(StringComparer.Ordinal);

        var missing = englishKeys.Except(keys).Order(StringComparer.Ordinal).ToArray();
        var extra = keys.Except(englishKeys).Order(StringComparer.Ordinal).ToArray();

        Assert.IsEmpty(missing, $"'{language}' lacks: {string.Join(", ", missing)}");
        Assert.IsEmpty(extra, $"'{language}' has keys English lacks: {string.Join(", ", extra)}");
    }

    [TestMethod]
    [DynamicData(nameof(OtherLanguages))]
    public void Table_UsesTheSamePlaceholdersAsEnglish(string language)
    {
        var table = Translations.For(language);
        foreach (var key in English.Keys)
        {
            CollectionAssert.AreEquivalent(Placeholders(English[key]), Placeholders(table[key]), $"'{language}' key '{key}'");
        }
    }

    [TestMethod]
    public void EveryTextKey_HasNonEmptyTextInEveryLanguage()
    {
        var keys = typeof(TextKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();
        Assert.IsNotEmpty(keys);

        foreach (var language in Translations.SupportedLanguages)
        {
            var table = Translations.For(language);
            foreach (var key in keys)
            {
                CollectionAssert.Contains(table.Keys.ToArray(), key, $"'{language}' lacks '{key}'");
                Assert.IsFalse(string.IsNullOrWhiteSpace(table[key]), $"'{language}' has no text for '{key}'");
            }
        }
    }

    [TestMethod]
    public void Parse_ReadsAFlatTable()
    {
        var table = Translations.Parse(Json("""{"a":"A","b":"B {x}"}"""), "xx");

        Assert.AreEqual("B {x}", table["b"]);
        Assert.HasCount(2, table);
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("""{"a":null}""")]
    public void Parse_RejectsMissingTexts(string json)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Translations.Parse(Json(json), "xx"));
    }

    [TestMethod]
    [DataRow("""{"a":"A","a":"B"}""")]
    [DataRow("""{"a":1}""")]
    [DataRow("""["a"]""")]
    public void Parse_RejectsMalformedTables(string json)
    {
        Assert.Throws<JsonException>(() => Translations.Parse(Json(json), "xx"));
    }

    private static MemoryStream Json(string json) => new(Encoding.UTF8.GetBytes(json));

    private static string[] Placeholders(string text) => [.. PlaceholderPattern().Matches(text).Select(match => match.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"\{[^{}]+\}")]
    private static partial Regex PlaceholderPattern();
}
