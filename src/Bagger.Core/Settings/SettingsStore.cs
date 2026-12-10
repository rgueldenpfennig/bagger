using System.Text.Json;
using System.Text.Json.Serialization;
using Bagger.Core.Audio;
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

    /// <summary>
    /// Version written into the stored JSON, for later migrations. Fields added later (the volume) are optional, so
    /// adding them kept the version: settings saved before them load with their defaults.
    /// </summary>
    public const int SchemaVersion = 1;

    private readonly IKeyValueStore _storage = storage ?? throw new ArgumentNullException(nameof(storage));

    /// <summary>
    /// The stored settings, each value replaced by its default when it is missing or invalid: language and units from
    /// <paramref name="browserLanguages"/>, the volume from <see cref="AudioVolume.Default"/>. Stored volumes out of
    /// range or between steps are normalized (see <see cref="AudioVolume.Normalize"/>).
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
        var volume = new AudioVolume(
            stored.MasterVolume ?? AudioVolume.DefaultMasterPercent,
            stored.EffectsVolume ?? AudioVolume.DefaultEffectsPercent,
            stored.Muted ?? false);
        return new PlayerSettings(language, ParseUnitSystem(stored.UnitSystem) ?? defaults.UnitSystem, volume);
    }

    /// <summary>Writes <paramref name="settings"/>; subscribe it to <see cref="PlayerSettings.Changed"/> to save every change.</summary>
    public void Save(PlayerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var volume = settings.Volume;
        var stored = new StoredSettings(SchemaVersion, settings.Language, settings.UnitSystem.ToString(), volume.Master, volume.Effects, volume.Muted);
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
/// <param name="MasterVolume">Master volume in percent; missing in settings saved before it existed.</param>
/// <param name="EffectsVolume">Effects volume in percent; missing in settings saved before it existed.</param>
/// <param name="Muted">Whether sound is off; missing in settings saved before it existed.</param>
internal sealed record StoredSettings(int Version, string? Language, string? UnitSystem, int? MasterVolume = null, int? EffectsVolume = null, bool? Muted = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StoredSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
