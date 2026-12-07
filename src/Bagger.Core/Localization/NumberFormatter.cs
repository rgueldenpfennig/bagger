using System.Globalization;

namespace Bagger.Core.Localization;

/// <summary>
/// Formats numbers with a language's decimal and thousands separators. A small formatter of its own
/// instead of .NET culture data, so the app ships without ICU (see the <c>InvariantGlobalization</c>
/// setting of Bagger.Web); the separators come from the translation tables.
/// </summary>
public sealed class NumberFormatter
{
    /// <summary>Most decimals <see cref="Format"/> accepts.</summary>
    public const int MaxDecimals = 15;

    // "N0".."N15": fixed decimals with thousands separators.
    private static readonly string[] Formats = [.. Enumerable.Range(0, MaxDecimals + 1).Select(d => "N" + d.ToString(CultureInfo.InvariantCulture))];

    private readonly NumberFormatInfo _format;

    /// <param name="decimalSeparator">E.g. "." in English, "," in German.</param>
    /// <param name="groupSeparator">Thousands separator, e.g. "," in English, "." in German.</param>
    public NumberFormatter(string decimalSeparator, string groupSeparator)
    {
        ArgumentException.ThrowIfNullOrEmpty(decimalSeparator);
        ArgumentNullException.ThrowIfNull(groupSeparator);
        _format = new NumberFormatInfo
        {
            NumberDecimalSeparator = decimalSeparator,
            NumberGroupSeparator = groupSeparator,
            NegativeSign = "-",
            NumberNegativePattern = 1, // "-n"
        };
    }

    /// <summary>The formatter for <paramref name="translations"/>' language.</summary>
    public static NumberFormatter For(Translations translations)
    {
        ArgumentNullException.ThrowIfNull(translations);
        return new(translations[TextKeys.DecimalSeparator], translations[TextKeys.GroupSeparator]);
    }

    /// <summary>
    /// Rounds <paramref name="value"/> to <paramref name="decimals"/> places (midpoints away from zero, as
    /// people round) and formats it with thousands separators, e.g. <c>1,234.5</c> or <c>1.234,5</c>.
    /// A value that rounds to zero never shows a minus sign.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite, or decimals is outside 0..15.</exception>
    public string Format(double value, int decimals)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Only finite numbers can be shown.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(decimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, MaxDecimals);
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        if (rounded == 0)
        {
            rounded = 0; // turns -0.0 into 0.0
        }

        return rounded.ToString(Formats[decimals], _format);
    }
}
