using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// The soil a digging tool holds, and how it takes soil up and pours it out (the rules are in <see cref="DigTuning"/>).
/// Whatever it removes from the soil it holds, and whatever it pours out it deposits, so the soil and the tool together
/// keep their volume.
/// </summary>
public sealed class ToolLoad
{
    private ITool? _tool;
    private ToolDigging? _digging;

    /// <summary>Soil in the tool in m³, between 0 and the tool's <see cref="ITool.Capacity"/>.</summary>
    public double FillVolume { get; private set; }

    /// <summary>True while the tool holds soil.</summary>
    public bool IsHoldingSoil => FillVolume > 0;

    /// <summary>True when the last <see cref="Step"/> cut soil.</summary>
    public bool IsCutting { get; private set; }

    /// <summary>
    /// Lets <paramref name="tool"/>, placed in the world by <paramref name="toolTransform"/> (rigid) and moving at
    /// <paramref name="tipVelocity"/> (m/s), work <paramref name="soil"/> for <paramref name="dt"/> seconds.
    /// <list type="bullet">
    /// <item>
    /// Cutting: while the tool tip moves at least <see cref="DigTuning.MinCuttingSpeed"/> along the direction the
    /// opening faces, the soil inside the tool's cutting shape is removed and added to <see cref="FillVolume"/>, up to
    /// the tool's capacity.
    /// </item>
    /// <item>
    /// Dumping: while the opening is tilted more than <see cref="DigTuning.HoldAngle"/> from straight up and the tool
    /// tip is above the soil surface, soil pours out at <see cref="DigTuning.ReleaseRate"/> and is deposited on the soil
    /// below the tip (and stays in the tool where there is no soil below). Below the surface the tool keeps its soil.
    /// </item>
    /// </list>
    /// A tool that does not dig does nothing.
    /// </summary>
    public void Step(ISoilVolume soil, ITool tool, in Matrix4x4 toolTransform, Vector3 tipVelocity, float dt)
    {
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dt);
        IsCutting = false;
        if (Digging(tool) is not { } digging)
        {
            return;
        }

        var opening = Opening(digging, toolTransform);
        if (CanCut(tool, opening, tipVelocity))
        {
            var removed = soil.Remove(digging.CuttingShape.Transform(toolTransform), tool.Capacity - FillVolume);
            FillVolume += removed;
            IsCutting = removed > 0;
        }

        var tip = Vector3.Transform(tool.TipPosition, toolTransform);
        if (IsHoldingSoil && opening.Y < MathF.Cos(DigTuning.HoldAngle) && tip.Y > soil.SurfaceHeight(tip.X, tip.Z))
        {
            FillVolume -= soil.Deposit(tip, Math.Min(FillVolume, DigTuning.ReleaseRate * dt));
        }
    }

    /// <summary>
    /// True when <paramref name="tool"/>, placed by <paramref name="toolTransform"/> and moving at
    /// <paramref name="tipVelocity"/>, would cut: it digs, it has room left and its tip moves at least
    /// <see cref="DigTuning.MinCuttingSpeed"/> along the direction its opening faces. Whether there is soil to cut is up
    /// to the soil (<see cref="ISoilVolume.VolumeInside"/>).
    /// </summary>
    public bool WouldCut(ITool tool, in Matrix4x4 toolTransform, Vector3 tipVelocity)
    {
        ArgumentNullException.ThrowIfNull(tool);
        return Digging(tool) is { } digging && CanCut(tool, Opening(digging, toolTransform), tipVelocity);
    }

    private bool CanCut(ITool tool, Vector3 opening, Vector3 tipVelocity) =>
        tool.Capacity - FillVolume > DigTuning.FullTolerance && Vector3.Dot(tipVelocity, opening) >= DigTuning.MinCuttingSpeed;

    private static Vector3 Opening(ToolDigging digging, in Matrix4x4 toolTransform) =>
        Vector3.Normalize(Vector3.TransformNormal(digging.OpeningNormal, toolTransform));

    // Tools build their digging description on every call, so it is kept for the tool last used.
    private ToolDigging? Digging(ITool tool)
    {
        if (!ReferenceEquals(tool, _tool))
        {
            _tool = tool;
            _digging = tool.Digging;
        }

        return _digging;
    }
}
