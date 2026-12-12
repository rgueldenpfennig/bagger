using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// How hard the soil resists a cutting tool, and how much that slows a joint. The force is a simplified form of the
/// Fundamental Earthmoving Equation (Reece 1964; McKyes, <i>Soil Cutting and Tillage</i>, 1985) for one soil type, with
/// its constants in <see cref="DigTuning"/>.
/// </summary>
public static class DigForce
{
    /// <summary>
    /// The force in N that resists a cutting edge <paramref name="width"/> meters wide, <paramref name="depth"/> meters
    /// below the soil surface, moving at <paramref name="speed"/> m/s through the soil:
    /// F = w · (γ · d² · Nγ + c · d · Nc) · (1 + k · v). Negative inputs count as 0.
    /// </summary>
    public static float Cutting(float width, float depth, float speed)
    {
        width = MathF.Max(0, width);
        depth = MathF.Max(0, depth);
        var soil = (DigTuning.SoilUnitWeight * depth * depth * DigTuning.WeightFactor) + (DigTuning.SoilCohesion * depth * DigTuning.CohesionFactor);
        return width * soil * (1 + (DigTuning.SpeedFactor * MathF.Max(0, speed)));
    }

    /// <summary>
    /// The share of its speed a joint keeps while it pushes a cut against <paramref name="force"/>:
    /// clamp(1 − F / <paramref name="maxForce"/>, 0, 1). A joint at its hydraulic limit stalls.
    /// </summary>
    public static float SpeedScale(float force, float maxForce) =>
        force <= 0 ? 1 : Math.Clamp(1 - (force / maxForce), 0, 1);

    /// <summary>
    /// Moves a joint's speed scale from <paramref name="scale"/> toward <paramref name="target"/> over
    /// <paramref name="dt"/> seconds: exponentially with <see cref="DigTuning.ResistanceTimeConstant"/>, but at least at
    /// <see cref="DigTuning.MinResistanceRate"/> (so it arrives) and by at most <see cref="DigTuning.MaxResistanceStep"/>.
    /// </summary>
    public static float Ease(float scale, float target, float dt)
    {
        var step = MathF.Abs(target - scale) * (1 - MathF.Exp(-dt / DigTuning.ResistanceTimeConstant));
        step = MathF.Min(MathF.Max(step, DigTuning.MinResistanceRate * dt), DigTuning.MaxResistanceStep);
        return ExcavatorMotion.Approach(scale, target, step);
    }

    /// <summary>
    /// How deep the tool's cutting edge (<see cref="ITool.TipPosition"/>), placed by <paramref name="toolTransform"/>,
    /// lies below the surface of <paramref name="soil"/>: between 0 (above the soil) and the opening's length
    /// (<see cref="ToolDigging.OpeningLength"/>), the thickest slice the opening can take in. The surface is the higher
    /// of the one above the edge and the one <see cref="DigTuning.CutLookahead"/> ahead of it (along the horizontal part
    /// of the opening's direction), where the soil the edge is about to cut is still untouched by this cut.
    /// </summary>
    public static float DepthOfCut(ISoilVolume soil, ITool tool, ToolDigging digging, in Matrix4x4 toolTransform)
    {
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentNullException.ThrowIfNull(digging);
        var tip = Vector3.Transform(tool.TipPosition, toolTransform);
        var opening = Vector3.Normalize(Vector3.TransformNormal(digging.OpeningNormal, toolTransform));
        var ahead = tip + (new Vector3(opening.X, 0, opening.Z) * DigTuning.CutLookahead);
        var surface = MathF.Max(soil.SurfaceHeight(tip.X, tip.Z), soil.SurfaceHeight(ahead.X, ahead.Z));
        return Math.Clamp(surface - tip.Y, 0, digging.OpeningLength);
    }
}
