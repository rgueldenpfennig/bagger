namespace Bagger.Core.Localization;

/// <summary>How quantities are shown. The simulation always uses SI units; this only affects display.</summary>
public enum UnitSystem
{
    /// <summary>m, cm, m³, km/h, t, kg.</summary>
    Metric,

    /// <summary>US customary units as used on US construction sites: ft, in, yd³, mph, US tons, lb.</summary>
    Imperial,
}
