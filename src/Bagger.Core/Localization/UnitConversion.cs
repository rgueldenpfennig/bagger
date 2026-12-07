namespace Bagger.Core.Localization;

/// <summary>
/// Conversions between SI units (used by the simulation) and the display units. The US customary
/// factors are exact by definition (international yard and pound, 1959).
/// </summary>
public static class UnitConversion
{
    /// <summary>Meters per inch.</summary>
    public const double MetersPerInch = 0.0254;

    /// <summary>Meters per foot.</summary>
    public const double MetersPerFoot = 0.3048;

    /// <summary>Cubic meters per cubic yard (0.9144³).</summary>
    public const double CubicMetersPerCubicYard = 0.764554857984;

    /// <summary>Meters per second per mile per hour (1609.344 m / 3600 s).</summary>
    public const double MetersPerSecondPerMph = 0.44704;

    /// <summary>Kilometers per hour per meter per second.</summary>
    public const double KmhPerMetersPerSecond = 3.6;

    /// <summary>Kilograms per pound.</summary>
    public const double KilogramsPerPound = 0.45359237;

    /// <summary>Pounds per US (short) ton.</summary>
    public const double PoundsPerUsTon = 2000;

    /// <summary>Kilograms per metric ton.</summary>
    public const double KilogramsPerTonne = 1000;

    /// <summary>Meters to inches.</summary>
    public static double MetersToInches(double meters) => meters / MetersPerInch;

    /// <summary>Inches to meters.</summary>
    public static double InchesToMeters(double inches) => inches * MetersPerInch;

    /// <summary>Meters to feet.</summary>
    public static double MetersToFeet(double meters) => meters / MetersPerFoot;

    /// <summary>Feet to meters.</summary>
    public static double FeetToMeters(double feet) => feet * MetersPerFoot;

    /// <summary>Cubic meters to cubic yards.</summary>
    public static double CubicMetersToCubicYards(double cubicMeters) => cubicMeters / CubicMetersPerCubicYard;

    /// <summary>Cubic yards to cubic meters.</summary>
    public static double CubicYardsToCubicMeters(double cubicYards) => cubicYards * CubicMetersPerCubicYard;

    /// <summary>Meters per second to kilometers per hour.</summary>
    public static double MetersPerSecondToKmh(double metersPerSecond) => metersPerSecond * KmhPerMetersPerSecond;

    /// <summary>Kilometers per hour to meters per second.</summary>
    public static double KmhToMetersPerSecond(double kmh) => kmh / KmhPerMetersPerSecond;

    /// <summary>Meters per second to miles per hour.</summary>
    public static double MetersPerSecondToMph(double metersPerSecond) => metersPerSecond / MetersPerSecondPerMph;

    /// <summary>Miles per hour to meters per second.</summary>
    public static double MphToMetersPerSecond(double mph) => mph * MetersPerSecondPerMph;

    /// <summary>Kilograms to pounds.</summary>
    public static double KilogramsToPounds(double kilograms) => kilograms / KilogramsPerPound;

    /// <summary>Pounds to kilograms.</summary>
    public static double PoundsToKilograms(double pounds) => pounds * KilogramsPerPound;

    /// <summary>Radians to degrees.</summary>
    public static double RadiansToDegrees(double radians) => radians * (180 / Math.PI);

    /// <summary>Degrees to radians.</summary>
    public static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180);
}
