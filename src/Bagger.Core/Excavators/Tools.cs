using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// A tool on the quick coupler. Its origin is the coupler pin; +X points toward the working point (the
/// cutting edge for buckets). Curling (a negative tool angle) moves the cutting edge toward −Y.
/// </summary>
public interface ITool : IExcavatorComponent
{
    /// <summary>Quick-coupler interface; the tool fits a stick with the same <see cref="Stick.CouplerClass"/>.</summary>
    string CouplerClass { get; }

    /// <summary>Overall width in meters.</summary>
    float Width { get; }

    /// <summary>Rated capacity in cubic meters (0 for tools that carry nothing).</summary>
    float Capacity { get; }

    /// <summary>The tool tip (the bucket's cutting edge, center) in the tool frame.</summary>
    Vector3 TipPosition { get; }
}

/// <summary>
/// Side profile of a bucket in the tool frame (XY), a convex polygon counter-clockwise: the opening edge runs
/// from <see cref="OpeningEdge"/> to the <see cref="Tip"/>; the shell bulges toward +Y.
/// </summary>
/// <param name="TipRadius">Distance from the coupler pin to the cutting edge in meters.</param>
/// <param name="ShellDepth">How far the back of the shell bulges above the pin–tip line, in meters.</param>
/// <param name="OpeningDrop">How far the opening's upper edge lies below the pin, in meters.</param>
public readonly record struct BucketProfile(float TipRadius, float ShellDepth, float OpeningDrop)
{
    /// <summary>Upper edge of the opening, near the pin.</summary>
    public Vector2 OpeningEdge => new(0.05f, -OpeningDrop);

    /// <summary>Cutting edge.</summary>
    public Vector2 Tip => new(TipRadius, 0);

    /// <summary>Bottom of the shell behind the cutting edge.</summary>
    public Vector2 Bottom => new(TipRadius - 0.2f, ShellDepth * 0.7f);

    /// <summary>Back of the shell.</summary>
    public Vector2 Back => new(TipRadius * 0.4f, ShellDepth);

    /// <summary>Top of the shell behind the pin, where the coupler holds it.</summary>
    public Vector2 Top => new(-0.1f, MathF.Min(0.2f, ShellDepth / 2));

    /// <summary>The corners, counter-clockwise: opening edge, tip, bottom, back, top.</summary>
    public IReadOnlyList<Vector2> Corners => [OpeningEdge, Tip, Bottom, Back, Top];

    /// <summary>Thickness of the shell and side plates in meters.</summary>
    public const float PlateThickness = 0.04f;

    /// <summary>Box around the profile (plates included) for a bucket of <paramref name="width"/>.</summary>
    public BoundingBox Bounds(float width)
    {
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var corner in Corners)
        {
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }

        var margin = new Vector2(PlateThickness);
        return new(new Vector3(min - margin, -width / 2), new Vector3(max + margin, width / 2));
    }
}

/// <summary>General-purpose digging bucket with teeth.</summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Width">Width in meters.</param>
/// <param name="Capacity">Rated capacity in cubic meters.</param>
/// <param name="Profile">Side profile.</param>
/// <param name="TeethCount">Number of teeth on the cutting edge.</param>
/// <param name="CouplerClass">Quick-coupler interface.</param>
public sealed record Bucket(
    string Id,
    string NameKey,
    float Width,
    float Capacity,
    BucketProfile Profile,
    int TeethCount,
    string CouplerClass) : ITool
{
    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.Tool;

    /// <inheritdoc />
    public BoundingBox Bounds => Profile.Bounds(Width);

    /// <inheritdoc />
    public Vector3 TipPosition => new(Profile.TipRadius, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [new(MountPointNames.CuttingEdge, TipPosition)];
}

/// <summary>Ditch-cleaning bucket: wide and shallow with a smooth cutting edge (no teeth) for grading and cleaning.</summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Width">Width in meters.</param>
/// <param name="Capacity">Rated capacity in cubic meters.</param>
/// <param name="Profile">Side profile.</param>
/// <param name="CouplerClass">Quick-coupler interface.</param>
public sealed record DitchBucket(
    string Id,
    string NameKey,
    float Width,
    float Capacity,
    BucketProfile Profile,
    string CouplerClass) : ITool
{
    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.Tool;

    /// <inheritdoc />
    public BoundingBox Bounds => Profile.Bounds(Width);

    /// <inheritdoc />
    public Vector3 TipPosition => new(Profile.TipRadius, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [new(MountPointNames.CuttingEdge, TipPosition)];
}
