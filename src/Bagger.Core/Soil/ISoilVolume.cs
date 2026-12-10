using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Soil;

/// <summary>
/// The diggable ground as gameplay code sees it: queries and edits in world space (meters, Y up) that make sense
/// for any representation, a heightfield today and voxels possibly later. Only the implementation (and its
/// <see cref="ISoilMesher"/>) knows how the soil is stored.
/// </summary>
/// <remarks>
/// Edits mark the <see cref="Chunks"/> whose look changed as dirty; a renderer collects them with
/// <see cref="ConsumeDirtyChunks"/> and re-meshes only those.
/// </remarks>
public interface ISoilVolume
{
    /// <summary>
    /// The space the soil can occupy: the horizontal extent (X and Z), the non-diggable floor (<c>Min.Y</c>) and the
    /// highest surface point (<c>Max.Y</c>).
    /// </summary>
    BoundingBox Bounds { get; }

    /// <summary>The volume of all soil above the floor in m³.</summary>
    double TotalVolume { get; }

    /// <summary>Every chunk of the soil, ordered by Z, then Y, then X.</summary>
    IReadOnlyList<SoilChunkId> Chunks { get; }

    /// <summary>
    /// Height of the top-most solid surface at (<paramref name="x"/>, <paramref name="z"/>). Outside the horizontal
    /// extent, the height at the nearest point of the edge.
    /// </summary>
    float SurfaceHeight(float x, float z);

    /// <summary>True if <paramref name="point"/> lies inside soil or the floor below it (on the surface counts).</summary>
    bool IsSolid(Vector3 point);

    /// <summary>
    /// Finds where <paramref name="ray"/> first meets the soil within <paramref name="maxDistance"/> meters. A ray
    /// that starts inside the soil hits at distance 0.
    /// </summary>
    bool Raycast(SoilRay ray, float maxDistance, out SoilHit hit);

    /// <summary>
    /// How much soil lies inside <paramref name="shape"/> in m³ (above the floor), the volume <see cref="Remove"/> would
    /// take without a limit. A read-only contact query: the soil and its chunks stay as they are.
    /// </summary>
    double VolumeInside(IToolShape shape);

    /// <summary>
    /// Removes the soil inside <paramref name="shape"/>, but never more than <paramref name="maxVolume"/> m³ and never
    /// below the floor. Soil above a removed part that the representation cannot leave hanging falls into the gap.
    /// </summary>
    /// <returns>The removed volume in m³.</returns>
    double Remove(IToolShape shape, double maxVolume);

    /// <summary>
    /// Drops <paramref name="volume"/> m³ of soil at <paramref name="position"/>, where it settles as a small pile on
    /// the surface below.
    /// </summary>
    /// <returns>The deposited volume in m³: all of it, or 0 if <paramref name="position"/> is outside the soil.</returns>
    double Deposit(Vector3 position, double volume);

    /// <summary>
    /// True when no slope is steeper than the angle of repose (about 35°) any more, or none was edited since the last
    /// <see cref="Settle"/> that finished.
    /// </summary>
    bool IsSettled { get; }

    /// <summary>
    /// Lets edited soil slump: slopes steeper than the angle of repose (about 35°) relax, deterministically and without
    /// changing <see cref="TotalVolume"/>. The work is spread over several calls: one call does at most
    /// <paramref name="budget"/> units of work on the parts that changed (a unit is representation-specific, e.g. one
    /// pass over a chunk), so its cost per tick stays bounded.
    /// </summary>
    /// <returns>The units of work done; 0 once <see cref="IsSettled"/>.</returns>
    int Settle(int budget);

    /// <summary>
    /// Returns the chunks changed since the last call, in the order of <see cref="Chunks"/>, and marks them clean. Returns an empty
    /// list (without allocating) when nothing changed.
    /// </summary>
    IReadOnlyList<SoilChunkId> ConsumeDirtyChunks();
}

/// <summary>Identifies a chunk of soil, the unit of change tracking and meshing.</summary>
/// <param name="X">Chunk column along X.</param>
/// <param name="Y">Chunk layer along Y (always 0 for representations with a single layer).</param>
/// <param name="Z">Chunk row along Z.</param>
public readonly record struct SoilChunkId(int X, int Y, int Z);

/// <summary>A half-line in world space.</summary>
public readonly record struct SoilRay
{
    /// <summary>Creates a ray; <paramref name="direction"/> is normalized.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> is zero or not finite.</exception>
    public SoilRay(Vector3 origin, Vector3 direction)
    {
        var length = direction.Length();
        if (!(length > 1e-6f) || !float.IsFinite(length))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), direction, "Must be a finite, non-zero vector.");
        }

        Origin = origin;
        Direction = direction / length;
    }

    /// <summary>Where the ray starts.</summary>
    public Vector3 Origin { get; }

    /// <summary>Unit direction of the ray.</summary>
    public Vector3 Direction { get; }

    /// <summary>The point <paramref name="distance"/> meters along the ray.</summary>
    public Vector3 At(float distance) => Origin + (Direction * distance);
}

/// <summary>Where a <see cref="SoilRay"/> meets the soil.</summary>
/// <param name="Point">World position of the hit.</param>
/// <param name="Normal">Unit surface normal at the hit, pointing out of the soil.</param>
/// <param name="Distance">Distance from the ray's origin in meters.</param>
public readonly record struct SoilHit(Vector3 Point, Vector3 Normal, float Distance);
