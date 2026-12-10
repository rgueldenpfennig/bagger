using System.Numerics;

namespace Bagger.Core.Graphics;

/// <summary>
/// Fits the directional light's shadow map around the shadow casters, every frame and deterministically.
/// </summary>
/// <remarks>
/// <para>
/// The light view only rotates (its eye is the world origin), so a texel of the map always covers the same patch of
/// the world. The fitted square is centered on the casters, its edge length is rounded up to whole
/// <see cref="SizeStep"/>s and its corner is snapped to whole texels. While the machine drives, the map therefore
/// moves by whole texels and keeps its texel size: the shadow's edges do not shimmer. Its size changes only when
/// the casters' extent crosses a step, e.g. when the machine turns or stretches its arm.
/// </para>
/// <para>
/// The depth range covers only the casters. Receivers behind the far plane (the ground under the machine) are
/// clamped to it in the shader, so they still receive the shadow.
/// </para>
/// </remarks>
public static class ShadowProjection
{
    /// <summary>The fitted square's edge length is a whole multiple of this, in meters.</summary>
    public const float SizeStep = 0.5f;

    /// <summary>Room around the casters on every side (also for the soft edge), in meters.</summary>
    public const float Margin = 0.25f;

    /// <summary>
    /// The light's view: from the world origin along <paramref name="lightDirection"/> (the direction the light
    /// travels). Up is +Y, or +Z for a light that falls almost vertically.
    /// </summary>
    public static Matrix4x4 LightView(Vector3 lightDirection)
    {
        var direction = Vector3.Normalize(lightDirection);
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(lightDirection), lightDirection, "Must be a finite, non-zero vector.");
        }

        var up = MathF.Abs(direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        return Matrix4x4.CreateLookAt(Vector3.Zero, direction, up);
    }

    /// <summary>
    /// Fits the shadow map around the world-space box <paramref name="casterMin"/>..<paramref name="casterMax"/> of
    /// every shadow caster, for a light traveling along <paramref name="lightDirection"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The settings have no resolution (<c>default</c>), or the box is empty or not finite.</exception>
    public static ShadowPass Fit(Vector3 lightDirection, Vector3 casterMin, Vector3 casterMax, in ShadowSettings settings)
    {
        if (settings.Resolution == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "Shadow settings need a resolution.");
        }

        if (!IsFinite(casterMin) || !IsFinite(casterMax) || casterMin.X > casterMax.X || casterMin.Y > casterMax.Y || casterMin.Z > casterMax.Z)
        {
            throw new ArgumentOutOfRangeException(nameof(casterMax), "The caster box must be finite and not empty.");
        }

        var view = LightView(lightDirection);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var corner = 0; corner < 8; corner++)
        {
            var point = Vector3.Transform(
                new Vector3(
                    (corner & 1) == 0 ? casterMin.X : casterMax.X,
                    (corner & 2) == 0 ? casterMin.Y : casterMax.Y,
                    (corner & 4) == 0 ? casterMin.Z : casterMax.Z),
                view);
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }

        // Rounding the size up a second time leaves at least two texels of slack, which the corner snapping uses up.
        var resolution = settings.Resolution;
        var extent = MathF.Max(max.X - min.X, max.Y - min.Y) + (2 * Margin);
        var size = RoundUp(extent);
        size = RoundUp(extent + (2 * size / resolution));
        var texel = size / resolution;
        var left = Snap(((min.X + max.X) / 2) - (size / 2), texel);
        var bottom = Snap(((min.Y + max.Y) / 2) - (size / 2), texel);

        // The view looks down −Z: the casters' depths along the light are −z.
        var near = -max.Z - Margin;
        var far = -min.Z + Margin;
        var projection = GlProjection.Orthographic(left, left + size, bottom, bottom + size, near, far);
        return new ShadowPass(view, projection, resolution, size, far - near, settings);
    }

    private static float RoundUp(float length) => MathF.Ceiling(length / SizeStep) * SizeStep;

    private static float Snap(float value, float texel) => MathF.Floor(value / texel) * texel;

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
