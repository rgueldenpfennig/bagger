namespace Bagger.Core.Excavators;

/// <summary>
/// The arcade digging rules shared by every digging tool (see <see cref="Excavator.Dig"/>). The tools differ only in
/// their shape and <see cref="ITool.Capacity"/>.
/// </summary>
public static class DigTuning
{
    /// <summary>
    /// The tool only cuts while its cutting edge moves at least this fast (m/s) along the opening's direction, so
    /// tiny movements do not scrape soil.
    /// </summary>
    public const float MinCuttingSpeed = 0.05f;

    /// <summary>
    /// How deep (m) the tool may be pushed into the soil while it does not cut: back-first, full, or too slow. A boom,
    /// stick or tool step that would push it deeper stops short (see <see cref="Excavator.Update"/>), and the machine
    /// cannot drive while the tool is deeper than this.
    /// </summary>
    public const float MaxPushDepth = 0.1f;

    /// <summary>While the tool cuts, boom, stick and tool move at this share of their speed, and the machine cannot drive.</summary>
    public const float Resistance = 0.5f;

    /// <summary>
    /// The tool holds its soil while its opening is tilted at most this far from straight up (radians; 90°: above
    /// horizontal). Tilted further, the soil pours out.
    /// </summary>
    public const float HoldAngle = MathF.PI / 2;

    /// <summary>How fast soil pours out of a tilted tool, in m³/s.</summary>
    public const double ReleaseRate = 1.0;

    /// <summary>A tool whose free capacity is below this (m³) counts as full, so rounding never leaves it scraping.</summary>
    public const double FullTolerance = 1e-9;
}
