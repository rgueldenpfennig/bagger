namespace Bagger.Core.Localization;

/// <summary>
/// Formats SI quantities from the simulation for display in the chosen <see cref="UnitSystem"/>.
/// Values are rounded half away from zero; a value that rounds to zero shows no minus sign. Number and
/// unit are joined by a no-break space (<see cref="NoBreakSpace"/>), so they never wrap apart.
/// </summary>
/// <remarks>
/// Rounding rules (decided on the rounded value, so e.g. 0.999 m becomes "1.00 m", never "100 cm"):
/// <list type="table">
/// <listheader><term>Quantity (SI input)</term><description>Metric / Imperial</description></listheader>
/// <item><term>Length (m)</term><description>
/// below 1 m: whole cm; below 10 m: 2 decimals; below 100 m: 1 decimal; else whole m.
/// / below 1 ft: whole in; below 100 ft: whole ft and in ("32 ft 10 in", "33 ft" when 0 in); else whole ft.
/// </description></item>
/// <item><term>Volume (m³)</term><description>below 100: 1 decimal, else whole; m³ / yd³.</description></item>
/// <item><term>Speed (m/s)</term><description>below 10: 1 decimal, else whole; km/h / mph.</description></item>
/// <item><term>Mass (kg)</term><description>
/// below 1 t: whole kg; then t with 1 decimal below 100 t, else whole t.
/// / below 1 US ton (2,000 lb): whole lb; then US tons ("tn") with 1 decimal below 100, else whole.
/// </description></item>
/// <item><term>Angle (rad)</term><description>whole degrees, no space ("35°"); the same in both systems.</description></item>
/// </list>
/// </remarks>
/// <param name="numbers">Number format of the display language.</param>
/// <param name="system">Unit system to show.</param>
public sealed class UnitFormatter(NumberFormatter numbers, UnitSystem system)
{
    /// <summary>Joins a number and its unit symbol.</summary>
    public const char NoBreakSpace = '\u00A0';

    private const int InchesPerFoot = 12;

    private readonly NumberFormatter _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    /// <summary>The unit system values are shown in.</summary>
    public UnitSystem System { get; } = Enum.IsDefined(system) ? system : throw new ArgumentOutOfRangeException(nameof(system));

    /// <summary>A length or depth, e.g. "1.25 m", "85 cm" or "32 ft 10 in".</summary>
    public string Length(double meters)
    {
        var (magnitude, negative) = Split(meters);
        if (System == UnitSystem.Metric)
        {
            // Below 10 m both cm and m with 2 decimals show whole centimeters: round once, then choose.
            var centimeters = Round(magnitude * 100, 0);
            return centimeters < 100 ? Quantity(centimeters, 0, "cm", negative)
                : centimeters < 1000 ? Quantity(centimeters / 100, 2, "m", negative)
                : Scaled(magnitude, "m", oneDecimalBelow: 100, negative);
        }

        var inches = (long)Round(UnitConversion.MetersToInches(magnitude), 0);
        if (inches < InchesPerFoot)
        {
            return Quantity(inches, 0, "in", negative);
        }

        if (inches >= 100 * InchesPerFoot)
        {
            return Quantity(Round(UnitConversion.MetersToFeet(magnitude), 0), 0, "ft", negative);
        }

        var (feet, rest) = Math.DivRem(inches, InchesPerFoot);
        var text = Quantity(feet, 0, "ft", negative);
        return rest == 0 ? text : $"{text} {Quantity(rest, 0, "in", negative: false)}";
    }

    /// <summary>A volume, e.g. soil in a bucket: "0.7 m³" or "0.9 yd³".</summary>
    public string Volume(double cubicMeters)
    {
        var (magnitude, negative) = Split(cubicMeters);
        return System == UnitSystem.Metric
            ? Scaled(magnitude, "m³", oneDecimalBelow: 100, negative)
            : Scaled(UnitConversion.CubicMetersToCubicYards(magnitude), "yd³", oneDecimalBelow: 100, negative);
    }

    /// <summary>A speed, e.g. "5.5 km/h" or "3.4 mph".</summary>
    public string Speed(double metersPerSecond)
    {
        var (magnitude, negative) = Split(metersPerSecond);
        return System == UnitSystem.Metric
            ? Scaled(UnitConversion.MetersPerSecondToKmh(magnitude), "km/h", oneDecimalBelow: 10, negative)
            : Scaled(UnitConversion.MetersPerSecondToMph(magnitude), "mph", oneDecimalBelow: 10, negative);
    }

    /// <summary>A mass, e.g. "850 kg", "21.5 t", "1,874 lb" or "23.7 tn".</summary>
    public string Mass(double kilograms)
    {
        var (magnitude, negative) = Split(kilograms);
        if (System == UnitSystem.Metric)
        {
            var wholeKilograms = Round(magnitude, 0);
            return wholeKilograms < UnitConversion.KilogramsPerTonne
                ? Quantity(wholeKilograms, 0, "kg", negative)
                : Scaled(magnitude / UnitConversion.KilogramsPerTonne, "t", oneDecimalBelow: 100, negative);
        }

        var pounds = UnitConversion.KilogramsToPounds(magnitude);
        var wholePounds = Round(pounds, 0);
        return wholePounds < UnitConversion.PoundsPerUsTon
            ? Quantity(wholePounds, 0, "lb", negative)
            : Scaled(pounds / UnitConversion.PoundsPerUsTon, "tn", oneDecimalBelow: 100, negative);
    }

    /// <summary>An angle in whole degrees, e.g. "35°"; the same in both unit systems.</summary>
    public string Angle(double radians)
    {
        var (magnitude, negative) = Split(radians);
        var degrees = Round(UnitConversion.RadiansToDegrees(magnitude), 0);
        return $"{Sign(degrees, negative)}{_numbers.Format(degrees, 0)}°";
    }

    private static (double Magnitude, bool Negative) Split(double value) =>
        double.IsFinite(value)
            ? (Math.Abs(value), value < 0)
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Only finite quantities can be shown.");

    private static double Round(double value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static string Sign(double roundedMagnitude, bool negative) => negative && roundedMagnitude > 0 ? "-" : string.Empty;

    // One decimal while the value rounded to one decimal stays below the limit, whole numbers from there.
    private string Scaled(double magnitude, string symbol, double oneDecimalBelow, bool negative)
    {
        var rounded = Round(magnitude, 1);
        return rounded < oneDecimalBelow
            ? Quantity(rounded, 1, symbol, negative)
            : Quantity(Round(magnitude, 0), 0, symbol, negative);
    }

    private string Quantity(double roundedMagnitude, int decimals, string symbol, bool negative) =>
        $"{Sign(roundedMagnitude, negative)}{_numbers.Format(roundedMagnitude, decimals)}{NoBreakSpace}{symbol}";
}
