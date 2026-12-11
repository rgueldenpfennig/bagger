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
    /// How deep (m) the tool may be pushed into the soil while it does not slice through it: back-first or too slow (a
    /// full tool that leads with its edge slices on, see <see cref="ToolLoad.WouldSlice"/>). A boom, stick or tool step
    /// that would push it deeper stops short (see <see cref="Excavator.Update"/>), and the machine cannot drive while
    /// the tool is deeper than this.
    /// </summary>
    public const float MaxPushDepth = 0.1f;

    /// <summary>
    /// How much more soil (as a share) than its cutting edge sweeps the tool may take in one step, so rounding and the
    /// soil's representation never starve a cut (see <see cref="ToolLoad.Step"/>).
    /// </summary>
    public const double SweptVolumeTolerance = 0.05;

    /// <summary>
    /// How far ahead of the cutting edge (m) the depth of cut also looks for the soil surface (see
    /// <see cref="DigForce.DepthOfCut"/>): right above the edge, the cut has already lowered it.
    /// </summary>
    public const float CutLookahead = 0.25f;

    /// <summary>Unit weight γ of the soil in N/m³: about 1.8 t/m³ of firm, moist soil under gravity.</summary>
    public const float SoilUnitWeight = 17_700f;

    /// <summary>Cohesion c of the soil in Pa (a firm clayey soil).</summary>
    public const float SoilCohesion = 10_000f;

    /// <summary>
    /// The weight factor Nγ of the Fundamental Earthmoving Equation. Real values for a bucket are smaller; this one is
    /// tuned for the arcade feel, so a 0.3 m deep cut halves the arm's speed against the spec-sheet forces.
    /// </summary>
    public const float WeightFactor = 18f;

    /// <summary>The cohesion factor Nc of the Fundamental Earthmoving Equation (tuned with <see cref="WeightFactor"/>).</summary>
    public const float CohesionFactor = 5f;

    /// <summary>How much faster cutting gets harder, in s/m: at 1 m/s the force is this share larger.</summary>
    public const float SpeedFactor = 0.1f;

    /// <summary>
    /// The time constant (s) with which a joint's dig speed scale eases toward its target, so the arm never jerks when
    /// it meets or leaves the soil.
    /// </summary>
    public const float ResistanceTimeConstant = 0.15f;

    /// <summary>The most a joint's dig speed scale changes in one step (20 percentage points).</summary>
    public const float MaxResistanceStep = 0.2f;

    /// <summary>
    /// The least a joint's dig speed scale moves per second toward its target, so the easing ends instead of creeping
    /// closer forever: after a cut it is back at 1 within half a second.
    /// </summary>
    public const float MinResistanceRate = 1f;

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
