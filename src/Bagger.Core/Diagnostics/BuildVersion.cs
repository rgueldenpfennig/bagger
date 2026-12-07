namespace Bagger.Core.Diagnostics;

/// <summary>
/// Turns the build's informational version (<c>AssemblyInformationalVersionAttribute</c>, e.g.
/// <c>0.2.0+&lt;sha&gt;</c>) into the version players see. A release (no pre-release label) shows only its
/// number; any other build keeps its label and a short commit hash, so it never looks released.
/// </summary>
public static class BuildVersion
{
    /// <summary>Shown when the build carries no version at all.</summary>
    public const string Unknown = "0.0.0-dev";

    /// <summary>Length of the commit hash kept in a development version.</summary>
    public const int ShortHashLength = 7;

    /// <summary>
    /// <c>"0.2.0+abc…"</c> → <c>"0.2.0"</c>; <c>"0.3.0-dev+abc1234def…"</c> → <c>"0.3.0-dev+abc1234"</c>;
    /// null or blank → <see cref="Unknown"/>.
    /// </summary>
    public static string ToDisplay(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
        {
            return Unknown;
        }

        var plus = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        var version = plus < 0 ? informationalVersion : informationalVersion[..plus];
        var metadata = plus < 0 ? string.Empty : informationalVersion[(plus + 1)..];
        if (!version.Contains('-', StringComparison.Ordinal) || metadata.Length == 0)
        {
            return version;
        }

        return $"{version}+{metadata[..Math.Min(ShortHashLength, metadata.Length)]}";
    }
}
