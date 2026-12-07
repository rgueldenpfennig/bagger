namespace Bagger.Core.Localization;

/// <summary>Everything needed to show text and quantities for one language and unit system.</summary>
public sealed class Localizer
{
    /// <param name="language">A supported language code (see <see cref="Translations.SupportedLanguages"/>).</param>
    /// <param name="unitSystem">The unit system quantities are shown in.</param>
    public Localizer(string language, UnitSystem unitSystem)
    {
        Text = Translations.For(language);
        Numbers = NumberFormatter.For(Text);
        Units = new UnitFormatter(Numbers, unitSystem);
    }

    /// <summary>Language code, e.g. <c>"de"</c>.</summary>
    public string Language => Text.Language;

    /// <summary>The unit system quantities are shown in.</summary>
    public UnitSystem UnitSystem => Units.System;

    /// <summary>Translated texts.</summary>
    public Translations Text { get; }

    /// <summary>Plain numbers in the language's format.</summary>
    public NumberFormatter Numbers { get; }

    /// <summary>SI quantities in the language's number format and the chosen unit system.</summary>
    public UnitFormatter Units { get; }
}
