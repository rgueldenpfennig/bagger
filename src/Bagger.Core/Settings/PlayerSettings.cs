using Bagger.Core.Audio;
using Bagger.Core.Localization;

namespace Bagger.Core.Settings;

/// <summary>
/// The player's choices that outlive a visit: display language, unit system and volume. Raises
/// <see cref="Changed"/> on every actual change, so screens and storage can follow immediately.
/// </summary>
public sealed class PlayerSettings
{
    private string _language;
    private UnitSystem _unitSystem;
    private AudioVolume _volume;

    /// <param name="language">A supported language code (see <see cref="Translations.SupportedLanguages"/>).</param>
    /// <param name="unitSystem">The unit system quantities are shown in.</param>
    /// <param name="volume">Volume and mute; defaults to <see cref="AudioVolume.Default"/>.</param>
    public PlayerSettings(string language, UnitSystem unitSystem, AudioVolume? volume = null)
    {
        _language = ValidLanguage(language);
        _unitSystem = ValidUnitSystem(unitSystem);
        _volume = volume ?? AudioVolume.Default;
    }

    /// <summary>Raised after <see cref="Language"/>, <see cref="UnitSystem"/> or <see cref="Volume"/> changed.</summary>
    public event Action<PlayerSettings>? Changed;

    /// <summary>Display language code, e.g. <c>"de"</c>. Setting it normalizes the code to lower case.</summary>
    /// <exception cref="ArgumentException">The language is not supported.</exception>
    public string Language
    {
        get => _language;
        set
        {
            var language = ValidLanguage(value);
            if (language != _language)
            {
                _language = language;
                Changed?.Invoke(this);
            }
        }
    }

    /// <summary>The unit system quantities are shown in.</summary>
    public UnitSystem UnitSystem
    {
        get => _unitSystem;
        set
        {
            var unitSystem = ValidUnitSystem(value);
            if (unitSystem != _unitSystem)
            {
                _unitSystem = unitSystem;
                Changed?.Invoke(this);
            }
        }
    }

    /// <summary>Master and effects volume and whether sound is muted.</summary>
    public AudioVolume Volume
    {
        get => _volume;
        set
        {
            if (value != _volume)
            {
                _volume = value;
                Changed?.Invoke(this);
            }
        }
    }

    /// <summary>Defaults for a first visit, from the browser's preferred languages (see <see cref="LocaleDefaults"/>).</summary>
    public static PlayerSettings FromBrowser(IReadOnlyList<string?> browserLanguages) =>
        new(LocaleDefaults.DetectLanguage(browserLanguages), LocaleDefaults.DetectUnitSystem(browserLanguages));

    private static string ValidLanguage(string language) =>
        Translations.IsSupported(language)
            ? language.ToLowerInvariant()
            : throw new ArgumentException($"Unsupported language '{language}'.", nameof(language));

    private static UnitSystem ValidUnitSystem(UnitSystem unitSystem) =>
        Enum.IsDefined(unitSystem) ? unitSystem : throw new ArgumentOutOfRangeException(nameof(unitSystem));
}
