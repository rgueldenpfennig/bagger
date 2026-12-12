using System.Numerics;
using Bagger.Core.Soil;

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

    /// <summary>How the tool digs, or null for a tool that does not dig.</summary>
    ToolDigging? Digging { get; }
}

/// <summary>How a digging tool takes up soil, in the tool frame.</summary>
/// <param name="CuttingShape">
/// The volume whose soil goes into the tool while it cuts: for a bucket, a box spanning its opening and reaching in to
/// the back of the shell.
/// </param>
/// <param name="OpeningNormal">
/// Unit direction the opening faces. The tool cuts while it moves this way (soil enters through the opening) and holds
/// soil while this points up (see <see cref="DigTuning"/>).
/// </param>
/// <param name="Outline">
/// Points on the tool's outer hull: how deep the tool is in the soil is how far the lowest of them lies below the
/// surface (see <see cref="ToolContact"/>). For a bucket, the corners of its <see cref="BucketProfile"/> on both side
/// plates.
/// </param>
public sealed record ToolDigging(OrientedBox CuttingShape, Vector3 OpeningNormal, IReadOnlyList<Vector3> Outline)
{
    /// <summary>
    /// How wide the tool cuts in meters: the cutting shape's extent along its Z axis (for a bucket, between the side
    /// plates).
    /// </summary>
    public float CuttingWidth => 2 * CuttingShape.HalfExtents.Z;

    /// <summary>
    /// How long the opening is in meters, from its upper edge to the cutting edge: the cutting shape's extent along its X
    /// axis. A cut never takes a thicker slice than this.
    /// </summary>
    public float OpeningLength => 2 * CuttingShape.HalfExtents.X;

    /// <summary>Equal when the shape, the opening and every outline point (in order) are equal.</summary>
    public bool Equals(ToolDigging? other) =>
        other is not null && CuttingShape == other.CuttingShape && OpeningNormal == other.OpeningNormal && Outline.SequenceEqual(other.Outline);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(CuttingShape, OpeningNormal, Outline.Count);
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

    /// <summary>
    /// How a bucket of <paramref name="width"/> with this profile digs: its cutting shape is a box on the opening (from
    /// the <see cref="OpeningEdge"/> to the <see cref="Tip"/>, between the side plates) that reaches in to the corner
    /// of the shell farthest from the opening.
    /// </summary>
    public ToolDigging Digging(float width)
    {
        var opening = Tip - OpeningEdge;
        var length = opening.Length();
        var along = opening / length;
        var inward = new Vector2(-along.Y, along.X);
        var depth = 0f;
        foreach (var corner in Corners)
        {
            depth = MathF.Max(depth, Vector2.Dot(corner - OpeningEdge, inward));
        }

        var center = OpeningEdge + (along * (length / 2)) + (inward * (depth / 2));
        var box = new OrientedBox(
            new Vector3(center, 0),
            new Vector3(length / 2, depth / 2, (width / 2) - PlateThickness),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(along.Y, along.X)));
        return new ToolDigging(box, new Vector3(-inward, 0), Outline(width));
    }

    /// <summary>
    /// The <see cref="Corners"/> on the outer faces of both side plates of a bucket of <paramref name="width"/> (ten
    /// points): first the five at −Z, then the five at +Z.
    /// </summary>
    public Vector3[] Outline(float width)
    {
        var corners = Corners;
        var outline = new Vector3[corners.Count * 2];
        for (var k = 0; k < corners.Count; k++)
        {
            outline[k] = new Vector3(corners[k], -width / 2);
            outline[k + corners.Count] = new Vector3(corners[k], width / 2);
        }

        return outline;
    }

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

    /// <inheritdoc />
    public ToolDigging Digging => Profile.Digging(Width);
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

    /// <inheritdoc />
    public ToolDigging Digging => Profile.Digging(Width);
}
