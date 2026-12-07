using System.Text.Json;
using System.Text.Json.Serialization;
using Bagger.Core.Localization;

namespace Bagger.Core.Settings;

/// <summary>
/// Loads and saves <see cref="PlayerSettings"/> as versioned JSON under <see cref="StorageKey"/>. Missing,
/// corrupt or unknown stored values fall back to the browser defaults, so storage can never stop the game
/// from starting.
/// </summary>
/// <param name="storage">Where the JSON lives.</param>
public sealed class SettingsStore(IKeyValueStore storage)
{
    /// <summary>Key of the settings in <see cref="IKeyValueStore"/>.</summary>
    public const string StorageKey = "bagger.settings";

    /// <summary>Version written into the stored JSON, for later migrations.</summary>
    public const int SchemaVersion = 1;

    private readonly IKeyValueStore _storage = storage ?? throw new ArgumentNullException(nameof(storage));

    /// <summary>
    /// The stored settings, each value replaced by the default from <paramref name="browserLanguages"/> when
    /// it is missing or invalid.
    /// </summary>
    public PlayerSettings Load(IReadOnlyList<string?> browserLanguages)
    {
        var defaults = PlayerSettings.FromBrowser(browserLanguages);
        var stored = Read();
        if (stored is null)
        {
            return defaults;
        }

        var language = Translations.IsSupported(stored.Language) ? stored.Language! : defaults.Language;
        return new PlayerSettings(language, ParseUnitSystem(stored.UnitSystem) ?? defaults.UnitSystem);
    }

    /// <summary>Writes <paramref name="settings"/>; subscribe it to <see cref="PlayerSettings.Changed"/> to save every change.</summary>
    public void Save(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var stored = new StoredSettings(SchemaVersion, settings.Language, settings.UnitSystem.ToString());
        _storage.Write(StorageKey, JsonSerializer.Serialize(stored, SettingsJsonContext.Default.StoredSettings));
    }

    // By name only: numbers or unknown names are invalid.
    private static UnitSystem? ParseUnitSystem(string? name)
    {
        foreach (var unitSystem in Enum.GetValues<UnitSystem>())
        {
            if (string.Equals(unitSystem.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return unitSystem;
            }
        }

        return null;
    }

    private StoredSettings? Read()
    {
        var json = _storage.Read(StorageKey);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, SettingsJsonContext.Default.StoredSettings);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>The stored form of <see cref="PlayerSettings"/>.</summary>
/// <param name="Version">Schema version (<see cref="SettingsStore.SchemaVersion"/>).</param>
/// <param name="Language">Language code, e.g. <c>"de"</c>.</param>
/// <param name="UnitSystem">Name of the <see cref="Localization.UnitSystem"/>, e.g. <c>"Metric"</c>.</param>
internal sealed record StoredSettings(int Version, string? Language, string? UnitSystem);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StoredSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
