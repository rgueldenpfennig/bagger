using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Soil;

/// <summary>
/// The grid of a <see cref="HeightfieldSoil"/>: a square of <see cref="Cells"/> × <see cref="Cells"/> cells centered on
/// the origin, with one height sample per grid point, split into square chunks of <see cref="ChunkCells"/> cells.
/// </summary>
public sealed record HeightfieldLayout
{
    /// <summary>The game's soil: 64 m × 64 m at 0.25 m spacing (257 × 257 samples) in 32 × 32-cell chunks, floor at −4 m.</summary>
    public static HeightfieldLayout Default { get; } = new(256, 0.25f, 32, -4f);

    /// <summary>Creates a layout.</summary>
    /// <param name="cells">Cells per side (positive, a multiple of <paramref name="chunkCells"/>).</param>
    /// <param name="spacing">Distance between neighboring samples in meters (positive).</param>
    /// <param name="chunkCells">Cells per chunk side (positive).</param>
    /// <param name="floor">Height of the non-diggable floor (bedrock) in meters.</param>
    public HeightfieldLayout(int cells, float spacing, int chunkCells, float floor)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cells);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkCells);
        if (cells % chunkCells != 0)
        {
            throw new ArgumentException("The cells per side must be a multiple of the chunk size.", nameof(cells));
        }

        if (!(spacing > 0) || !float.IsFinite(spacing))
        {
            throw new ArgumentOutOfRangeException(nameof(spacing), spacing, "Must be a positive, finite number.");
        }

        Cells = cells;
        Spacing = spacing;
        ChunkCells = chunkCells;
        Floor = floor;
    }

    /// <summary>Cells per side.</summary>
    public int Cells { get; }

    /// <summary>Distance between neighboring samples in meters.</summary>
    public float Spacing { get; }

    /// <summary>Cells per chunk side.</summary>
    public int ChunkCells { get; }

    /// <summary>Height of the non-diggable floor in meters.</summary>
    public float Floor { get; }

    /// <summary>Samples per side (<see cref="Cells"/> + 1).</summary>
    public int Samples => Cells + 1;

    /// <summary>Chunks per side.</summary>
    public int ChunksPerSide => Cells / ChunkCells;

    /// <summary>Edge length in meters.</summary>
    public float Size => Cells * Spacing;

    /// <summary>The lowest X and Z coordinate (the grid spans [<see cref="Min"/>, −<see cref="Min"/>]).</summary>
    public float Min => -Size / 2;

    /// <summary>World X (or Z) of sample column (or row) <paramref name="index"/>.</summary>
    public float Coordinate(int index) => Min + (index * Spacing);
}

/// <summary>
/// <see cref="ISoilVolume"/> stored as a heightfield: one surface height per grid point over a flat, non-diggable
/// floor. The surface between samples is made of two triangles per cell, split along the diagonal from the
/// (−X, −Z) to the (+X, +Z) corner, exactly as <see cref="HeightfieldMesher"/> draws it. Volumes sum each sample's
/// height above the floor times the area it stands for (<see cref="SampleArea"/>, the trapezoidal rule), and edits
/// change heights by exactly the volume they move, so they conserve it (up to floating-point rounding).
/// </summary>
public sealed class HeightfieldSoil : ISoilVolume
{
    private static readonly SoilChunkId[] NoChunks = [];

    // The steepest a deposited pile gets (angle of repose of loose soil).
    private static readonly float PileSlope = MathF.Tan(35 * MathF.PI / 180);

    private readonly double[] _heights;
    private readonly float[] _original;
    private readonly bool[] _dirty;
    private readonly SoilChunkId[] _chunks;
    private int _dirtyCount;
    private double _volume;
    private float _top;
    private bool _statsValid;

    /// <summary>Creates a heightfield whose surface follows <paramref name="surface"/>.</summary>
    /// <param name="layout">The grid; defaults to <see cref="HeightfieldLayout.Default"/>.</param>
    /// <param name="surface">Surface height at (x, z); defaults to a flat surface at 0. Never below the floor.</param>
    /// <param name="originalSurface">
    /// The untouched surface that digging depth is measured from (see <see cref="GetOriginalHeight"/>); defaults to
    /// <paramref name="surface"/>. A different one makes the soil start out as if already dug or filled.
    /// </param>
    public HeightfieldSoil(HeightfieldLayout? layout = null, Func<float, float, float>? surface = null, Func<float, float, float>? originalSurface = null)
    {
        Layout = layout ?? HeightfieldLayout.Default;
        var samples = Layout.Samples;
        _heights = new double[samples * samples];
        _original = new float[samples * samples];
        for (var j = 0; j < samples; j++)
        {
            var z = Layout.Coordinate(j);
            for (var i = 0; i < samples; i++)
            {
                var x = Layout.Coordinate(i);
                var height = MathF.Max(Layout.Floor, surface?.Invoke(x, z) ?? 0f);
                _heights[Index(i, j)] = height;
                _original[Index(i, j)] = originalSurface is null ? height : MathF.Max(Layout.Floor, originalSurface(x, z));
            }
        }

        var chunks = Layout.ChunksPerSide;
        _dirty = new bool[chunks * chunks];
        _chunks = new SoilChunkId[chunks * chunks];
        for (var cz = 0; cz < chunks; cz++)
        {
            for (var cx = 0; cx < chunks; cx++)
            {
                _chunks[(cz * chunks) + cx] = new SoilChunkId(cx, 0, cz);
            }
        }
    }

    /// <summary>The grid.</summary>
    public HeightfieldLayout Layout { get; }

    /// <inheritdoc />
    public BoundingBox Bounds
    {
        get
        {
            UpdateStats();
            return new BoundingBox(new Vector3(Layout.Min, Layout.Floor, Layout.Min), new Vector3(-Layout.Min, _top, -Layout.Min));
        }
    }

    /// <inheritdoc />
    public double TotalVolume
    {
        get
        {
            UpdateStats();
            return _volume;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<SoilChunkId> Chunks => _chunks;

    /// <summary>Surface height at sample (<paramref name="i"/>, <paramref name="j"/>): column i along X, row j along Z.</summary>
    public double GetHeight(int i, int j) => _heights[Index(i, j)];

    /// <summary>Height of the untouched surface at sample (<paramref name="i"/>, <paramref name="j"/>).</summary>
    public float GetOriginalHeight(int i, int j) => _original[Index(i, j)];

    /// <summary>The area a sample stands for in m²: a full cell inside, half a cell on an edge, a quarter in a corner.</summary>
    public double SampleArea(int i, int j)
    {
        var last = Layout.Cells;
        var area = (double)Layout.Spacing * Layout.Spacing;
        return area * (i == 0 || i == last ? 0.5 : 1) * (j == 0 || j == last ? 0.5 : 1);
    }

    /// <inheritdoc />
    public float SurfaceHeight(float x, float z) => Surface(x, z, out _);

    /// <inheritdoc />
    public bool IsSolid(Vector3 point) => IsInside(point.X, point.Z) && point.Y <= SurfaceHeight(point.X, point.Z);

    /// <inheritdoc />
    public bool Raycast(SoilRay ray, float maxDistance, out SoilHit hit)
    {
        if (IsSolid(ray.Origin))
        {
            Surface(ray.Origin.X, ray.Origin.Z, out var normal);
            hit = new SoilHit(ray.Origin, normal, 0);
            return true;
        }

        // March in half-cell steps, then bisect the step that went from air into soil.
        var step = Layout.Spacing / 2;
        var outside = 0f;
        for (var distance = step; outside < maxDistance; distance += step)
        {
            var inside = MathF.Min(distance, maxDistance);
            if (IsSolid(ray.At(inside)))
            {
                for (var k = 0; k < 32; k++)
                {
                    var middle = (outside + inside) / 2;
                    if (IsSolid(ray.At(middle)))
                    {
                        inside = middle;
                    }
                    else
                    {
                        outside = middle;
                    }
                }

                var point = ray.At(inside);
                Surface(point.X, point.Z, out var normal);
                hit = new SoilHit(point, normal, inside);
                return true;
            }

            outside = inside;
        }

        hit = default;
        return false;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Every sample column whose vertical line passes through <paramref name="shape"/> loses the part of the span that
    /// lies in soil above the floor. A shape below the surface lowers the column by that amount too: the heightfield
    /// cannot keep the soil above it hanging. When more than <paramref name="maxVolume"/> could be removed, every
    /// column loses the same fraction of its share.
    /// </remarks>
    public double Remove(IToolShape shape, double maxVolume)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (!(maxVolume > 0) || !TryGetSampleRange(shape.Bounds, out var i0, out var i1, out var j0, out var j1))
        {
            return 0;
        }

        var possible = 0.0;
        for (var j = j0; j <= j1; j++)
        {
            for (var i = i0; i <= i1; i++)
            {
                possible += Overlap(shape, i, j) * SampleArea(i, j);
            }
        }

        if (possible <= 0)
        {
            return 0;
        }

        var share = possible > maxVolume ? maxVolume / possible : 1.0;
        var removed = 0.0;
        var changed = new SampleRange();
        for (var j = j0; j <= j1; j++)
        {
            for (var i = i0; i <= i1; i++)
            {
                var cut = Overlap(shape, i, j) * share;
                if (cut > 0)
                {
                    _heights[Index(i, j)] -= cut;
                    removed += cut * SampleArea(i, j);
                    changed.Add(i, j);
                }
            }
        }

        MarkChanged(changed);
        return removed;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The soil forms a cone around (X, Z) of <paramref name="position"/>, as wide as a cone of that volume at the
    /// angle of repose (at least two cells in radius). Parts of it beyond the edge are spread over the rest.
    /// </remarks>
    public double Deposit(Vector3 position, double volume)
    {
        if (!(volume > 0) || !double.IsFinite(volume) || !IsInside(position.X, position.Z))
        {
            return 0;
        }

        var radius = MathF.Max(2 * Layout.Spacing, MathF.Cbrt((float)(3 * volume / (Math.PI * PileSlope))));
        var reach = new Vector3(radius, 0, radius);
        TryGetSampleRange(new BoundingBox(position - reach, position + reach), out var i0, out var i1, out var j0, out var j1);

        // Spread in proportion to the cone's height over each sample, so the added volume is exactly `volume`.
        var weight = 0.0;
        for (var j = j0; j <= j1; j++)
        {
            for (var i = i0; i <= i1; i++)
            {
                weight += Cone(position, radius, i, j) * SampleArea(i, j);
            }
        }

        var changed = new SampleRange();
        for (var j = j0; j <= j1; j++)
        {
            for (var i = i0; i <= i1; i++)
            {
                var cone = Cone(position, radius, i, j);
                if (cone > 0)
                {
                    _heights[Index(i, j)] += volume * cone / weight;
                    changed.Add(i, j);
                }
            }
        }

        MarkChanged(changed);
        return volume;
    }

    /// <inheritdoc />
    public IReadOnlyList<SoilChunkId> ConsumeDirtyChunks()
    {
        if (_dirtyCount == 0)
        {
            return NoChunks;
        }

        var result = new SoilChunkId[_dirtyCount];
        var next = 0;
        for (var k = 0; k < _dirty.Length; k++)
        {
            if (_dirty[k])
            {
                result[next++] = _chunks[k];
                _dirty[k] = false;
            }
        }

        _dirtyCount = 0;
        return result;
    }

    private int Index(int i, int j) => (j * Layout.Samples) + i;

    private bool IsInside(float x, float z) =>
        x >= Layout.Min && x <= -Layout.Min && z >= Layout.Min && z <= -Layout.Min;

    // Height and face normal of the surface at (x, z), clamped onto the grid.
    private float Surface(float x, float z, out Vector3 normal)
    {
        var spacing = Layout.Spacing;
        var last = Layout.Cells;
        var fx = (Math.Clamp(x, Layout.Min, -Layout.Min) - Layout.Min) / spacing;
        var fz = (Math.Clamp(z, Layout.Min, -Layout.Min) - Layout.Min) / spacing;
        var i = Math.Min((int)fx, last - 1);
        var j = Math.Min((int)fz, last - 1);
        fx -= i;
        fz -= j;
        var h00 = (float)_heights[Index(i, j)];
        var h10 = (float)_heights[Index(i + 1, j)];
        var h01 = (float)_heights[Index(i, j + 1)];
        var h11 = (float)_heights[Index(i + 1, j + 1)];

        // Two triangles per cell, split along the (0, 0)–(1, 1) diagonal.
        float slopeX, slopeZ, height;
        if (fz >= fx)
        {
            slopeX = h11 - h01;
            slopeZ = h01 - h00;
            height = h00 + (fx * slopeX) + (fz * slopeZ);
        }
        else
        {
            slopeX = h10 - h00;
            slopeZ = h11 - h10;
            height = h00 + (fx * slopeX) + (fz * slopeZ);
        }

        normal = Vector3.Normalize(new Vector3(-slopeX / spacing, 1, -slopeZ / spacing));
        return height;
    }

    // How much of column (i, j) lies inside the shape: soil between the floor and the surface.
    private double Overlap(IToolShape shape, int i, int j)
    {
        if (!shape.TryGetVerticalSpan(Layout.Coordinate(i), Layout.Coordinate(j), out var bottom, out var top))
        {
            return 0;
        }

        return Math.Max(0, Math.Min(top, _heights[Index(i, j)]) - Math.Max(bottom, Layout.Floor));
    }

    private float Cone(Vector3 center, float radius, int i, int j)
    {
        var dx = Layout.Coordinate(i) - center.X;
        var dz = Layout.Coordinate(j) - center.Z;
        return MathF.Max(0, 1 - (MathF.Sqrt((dx * dx) + (dz * dz)) / radius));
    }

    // The samples whose (x, z) lie inside the box's horizontal extent; false if there are none.
    private bool TryGetSampleRange(BoundingBox box, out int i0, out int i1, out int j0, out int j1)
    {
        i0 = FirstAtOrAbove(box.Min.X);
        i1 = LastAtOrBelow(box.Max.X);
        j0 = FirstAtOrAbove(box.Min.Z);
        j1 = LastAtOrBelow(box.Max.Z);
        return i0 <= i1 && j0 <= j1;
    }

    private int FirstAtOrAbove(float value) =>
        (int)Math.Clamp(Math.Ceiling((value - Layout.Min) / Layout.Spacing), 0, Layout.Cells + 1);

    private int LastAtOrBelow(float value) =>
        (int)Math.Clamp(Math.Floor((value - Layout.Min) / Layout.Spacing), -1, Layout.Cells);

    // A changed sample moves its own vertex and, through the smooth normals, its neighbors' shading: every chunk that
    // meshes a sample next to a changed one is dirty. Callers change at least one sample.
    private void MarkChanged(SampleRange changed)
    {
        _statsValid = false;
        var size = Layout.ChunkCells;
        var chunks = Layout.ChunksPerSide;
        var cx0 = ChunkFrom(changed.I0 - 1, size);
        var cx1 = Math.Min(chunks - 1, (changed.I1 + 1) / size);
        var cz0 = ChunkFrom(changed.J0 - 1, size);
        var cz1 = Math.Min(chunks - 1, (changed.J1 + 1) / size);
        for (var cz = cz0; cz <= cz1; cz++)
        {
            for (var cx = cx0; cx <= cx1; cx++)
            {
                var k = (cz * chunks) + cx;
                if (!_dirty[k])
                {
                    _dirty[k] = true;
                    _dirtyCount++;
                }
            }
        }
    }

    // The first chunk that meshes sample `index` (chunk c meshes samples c·size … (c + 1)·size).
    private static int ChunkFrom(int index, int size) => Math.Max(0, ((index + size - 1) / size) - 1);

    private void UpdateStats()
    {
        if (_statsValid)
        {
            return;
        }

        var volume = 0.0;
        var top = double.NegativeInfinity;
        var samples = Layout.Samples;
        for (var j = 0; j < samples; j++)
        {
            for (var i = 0; i < samples; i++)
            {
                var height = _heights[Index(i, j)];
                volume += (height - Layout.Floor) * SampleArea(i, j);
                top = Math.Max(top, height);
            }
        }

        _volume = volume;
        _top = (float)top;
        _statsValid = true;
    }

    // The bounding box (in sample indices) of the samples an edit changed.
    private struct SampleRange()
    {
        public int I0 = int.MaxValue;
        public int I1 = int.MinValue;
        public int J0 = int.MaxValue;
        public int J1 = int.MinValue;

        public void Add(int i, int j)
        {
            I0 = Math.Min(I0, i);
            I1 = Math.Max(I1, i);
            J0 = Math.Min(J0, j);
            J1 = Math.Max(J1, j);
        }
    }
}
