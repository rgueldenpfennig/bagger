using System.Numerics;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// How a digging tool touches the soil: its penetration depth, from the tool's <see cref="ToolDigging.Outline"/>. The
/// excavator uses it to keep a tool that does not cut from being pushed through the soil (see
/// <see cref="Excavator.Update"/>).
/// </summary>
public static class ToolContact
{
    /// <summary>
    /// How deep the tool is in <paramref name="soil"/> in meters: how far the lowest point of
    /// <paramref name="outline"/> (tool frame), placed by <paramref name="toolTransform"/>, lies below the surface; 0
    /// when the whole outline is above it.
    /// </summary>
    public static float Depth(ISoilVolume soil, IReadOnlyList<Vector3> outline, in Matrix4x4 toolTransform)
    {
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentNullException.ThrowIfNull(outline);
        var depth = 0f;
        for (var k = 0; k < outline.Count; k++)
        {
            var point = Vector3.Transform(outline[k], toolTransform);
            depth = MathF.Max(depth, soil.SurfaceHeight(point.X, point.Z) - point.Y);
        }

        return depth;
    }
}
