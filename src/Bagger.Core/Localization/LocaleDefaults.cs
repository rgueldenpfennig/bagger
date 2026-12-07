namespace Bagger.Core.Localization;

/// <summary>
/// Picks the default language and unit system from the browser's preferred languages
/// (<c>navigator.languages</c>, BCP 47 tags such as <c>"de-DE"</c>), for players without saved settings.
/// </summary>
public static class LocaleDefaults
{
    // Regions that use US customary units: United States, Liberia, Myanmar.
    private static readonly string[] ImperialRegions = ["US", "LR", "MM"];

    /// <summary>
    /// The first preferred language the game has a table for (e.g. <c>de-AT</c> → <c>"de"</c>), otherwise
    /// English.
    /// </summary>
    public static string DetectLanguage(IReadOnlyList<string?> browserLanguages)
    {
        ArgumentNullException.ThrowIfNull(browserLanguages);
        foreach (var tag in browserLanguages)
        {
            var language = PrimarySubtag(tag);
            if (Translations.IsSupported(language))
            {
                return language.ToLowerInvariant();
            }
        }

        return Translations.FallbackLanguage;
    }

    /// <summary>
    /// Imperial when the browser's locale (the first preferred language) has a US, Liberian or Myanmar
    /// region (<c>en-US</c>, <c>en-LR</c>, <c>my-MM</c>), otherwise metric.
    /// </summary>
    public static UnitSystem DetectUnitSystem(IReadOnlyList<string?> browserLanguages)
    {
        ArgumentNullException.ThrowIfNull(browserLanguages);
        var locale = browserLanguages.FirstOrDefault(tag => !string.IsNullOrWhiteSpace(tag));
        var region = Region(locale);
        return region is not null && ImperialRegions.Contains(region, StringComparer.OrdinalIgnoreCase)
            ? UnitSystem.Imperial
            : UnitSystem.Metric;
    }

    /// <summary>The language subtag of a tag, e.g. <c>"de"</c> for <c>"de-DE"</c>; empty for null.</summary>
    internal static string PrimarySubtag(string? tag) => Subtags(tag) is [var first, ..] ? first : string.Empty;

    /// <summary>
    /// The region subtag (two letters or three digits) after the language and an optional script, e.g.
    /// <c>"TW"</c> for <c>"zh-Hant-TW"</c>; null when the tag has none.
    /// </summary>
    internal static string? Region(string? tag)
    {
        var subtags = Subtags(tag);
        for (var i = 1; i < subtags.Length && i <= 2; i++)
        {
            var subtag = subtags[i];
            if ((subtag.Length == 2 && subtag.All(char.IsAsciiLetter)) || (subtag.Length == 3 && subtag.All(char.IsAsciiDigit)))
            {
                return subtag;
            }
        }

        return null;
    }

    // Browsers use "-"; "_" (POSIX style) is accepted too.
    private static string[] Subtags(string? tag) =>
        string.IsNullOrWhiteSpace(tag) ? [] : tag.Trim().Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries);
}
