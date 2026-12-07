using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bagger.Core.Localization;

/// <summary>
/// One language's translation table: player-facing texts addressed by keys (see <see cref="TextKeys"/>).
/// The tables are embedded JSON files (<c>Localization/Translations/&lt;code&gt;.json</c>), read with
/// source-generated, trim-safe deserialization. A key missing in a language falls back to English; a key
/// missing everywhere returns the key itself, so a gap is visible instead of crashing the game.
/// </summary>
public sealed class Translations
{
    /// <summary>Language code of the fallback table, which defines the complete set of keys.</summary>
    public const string FallbackLanguage = "en";

    private const string ResourcePrefix = "Bagger.Core.Localization.Translations.";
    private const string ResourceSuffix = ".json";

    private static readonly Lazy<Dictionary<string, Translations>> All = new(LoadAll);

    private readonly IReadOnlyDictionary<string, string> _table;
    private readonly Translations? _fallback;

    /// <param name="language">Language code, e.g. <c>"de"</c>.</param>
    /// <param name="table">Texts by key.</param>
    /// <param name="fallback">Table consulted for keys this one lacks.</param>
    internal Translations(string language, IReadOnlyDictionary<string, string> table, Translations? fallback)
    {
        Language = language;
        _table = table;
        _fallback = fallback;
    }

    /// <summary>
    /// Codes of all languages with a table, the fallback language first, the others in ordinal order.
    /// </summary>
    public static IReadOnlyList<string> SupportedLanguages { get; } = [.. All.Value.Keys
        .OrderBy(code => code == FallbackLanguage ? 0 : 1)
        .ThenBy(code => code, StringComparer.Ordinal)];

    /// <summary>Language code of this table, e.g. <c>"de"</c>.</summary>
    public string Language { get; }

    /// <summary>The keys this table defines itself (without fallback).</summary>
    public IEnumerable<string> Keys => _table.Keys;

    /// <summary>The text for <paramref name="key"/> (see <see cref="Get"/>).</summary>
    public string this[string key] => Get(key);

    /// <summary>True if a table exists for <paramref name="language"/> (case-insensitive code).</summary>
    public static bool IsSupported(string? language) =>
        language is not null && All.Value.ContainsKey(language.ToLowerInvariant());

    /// <summary>The table for <paramref name="language"/> (case-insensitive code).</summary>
    /// <exception cref="ArgumentException">No table exists for the language.</exception>
    public static Translations For(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return All.Value.TryGetValue(language.ToLowerInvariant(), out var table)
            ? table
            : throw new ArgumentException($"Unsupported language '{language}'.", nameof(language));
    }

    /// <summary>
    /// The text for <paramref name="key"/>: from this table, else from the English table, else the key itself.
    /// </summary>
    public string Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _table.TryGetValue(key, out var text) ? text
            : _fallback is not null ? _fallback.Get(key)
            : key;
    }

    /// <summary>
    /// The text for <paramref name="key"/> with its <c>{name}</c> placeholders replaced by
    /// <paramref name="values"/> (see <see cref="FormatTemplate"/>).
    /// </summary>
    public string Format(string key, params ReadOnlySpan<(string Name, string Value)> values) =>
        FormatTemplate(Get(key), values);

    /// <summary>
    /// Replaces each <c>{name}</c> in <paramref name="template"/> with the matching value. Placeholders
    /// without a value stay as they are, so a missing argument is visible in the game.
    /// </summary>
    public static string FormatTemplate(string template, params ReadOnlySpan<(string Name, string Value)> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        var open = template.IndexOf('{', StringComparison.Ordinal);
        if (open < 0)
        {
            return template;
        }

        var result = new StringBuilder(template.Length + 16);
        var position = 0;
        while (open >= 0)
        {
            var close = template.IndexOf('}', open + 1);
            if (close < 0)
            {
                break;
            }

            result.Append(template, position, open - position);
            var name = template.AsSpan(open + 1, close - open - 1);
            if (TryFind(values, name, out var value))
            {
                result.Append(value);
            }
            else
            {
                result.Append(template, open, close - open + 1);
            }

            position = close + 1;
            open = template.IndexOf('{', position);
        }

        return result.Append(template, position, template.Length - position).ToString();
    }

    private static bool TryFind(ReadOnlySpan<(string Name, string Value)> values, ReadOnlySpan<char> name, out string value)
    {
        foreach (var (candidate, text) in values)
        {
            if (name.SequenceEqual(candidate))
            {
                value = text;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private static Dictionary<string, Translations> LoadAll()
    {
        var assembly = typeof(Translations).Assembly;
        var tables = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !resource.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            var language = resource[ResourcePrefix.Length..^ResourceSuffix.Length];
            using var stream = assembly.GetManifestResourceStream(resource)!;
            tables[language] = Parse(stream, language);
        }

        if (!tables.TryGetValue(FallbackLanguage, out var fallbackTable))
        {
            throw new InvalidOperationException($"The '{FallbackLanguage}' translation table is missing.");
        }

        var fallback = new Translations(FallbackLanguage, fallbackTable, fallback: null);
        var result = new Dictionary<string, Translations>(StringComparer.Ordinal) { [FallbackLanguage] = fallback };
        foreach (var (language, table) in tables)
        {
            if (language != FallbackLanguage)
            {
                result[language] = new Translations(language, table, fallback);
            }
        }

        return result;
    }

    /// <summary>Reads one table; every value must be a string.</summary>
    internal static Dictionary<string, string> Parse(Stream json, string language)
    {
        var table = JsonSerializer.Deserialize(json, TranslationsJsonContext.Default.DictionaryStringString)
            ?? throw new InvalidDataException($"Translation table '{language}' is null.");
        foreach (var (key, value) in table)
        {
            if (value is null)
            {
                throw new InvalidDataException($"Translation table '{language}' has no text for '{key}'.");
            }
        }

        return table;
    }
}

[JsonSourceGenerationOptions(AllowDuplicateProperties = false)]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class TranslationsJsonContext : JsonSerializerContext;
