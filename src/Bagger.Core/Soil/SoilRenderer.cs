using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Soil;

/// <summary>
/// Draws an <see cref="ISoilVolume"/> as one mesh per chunk. All chunks are meshed and uploaded once per graphics
/// device; after that only the chunks the soil reports as dirty are meshed again and re-uploaded, at most
/// <see cref="MaxChunksPerFrame"/> per frame (the rest wait for the next frames, oldest first).
/// </summary>
public sealed class SoilRenderer
{
    /// <summary>How many dirty chunks are rebuilt per frame unless configured otherwise.</summary>
    public const int DefaultMaxChunksPerFrame = 8;

    private readonly ISoilVolume _soil;
    private readonly ISoilMesher _mesher;
    private readonly Dictionary<SoilChunkId, int> _handles = [];
    private readonly List<SoilChunkId> _pending = [];
    private IGraphicsDevice? _owner;

    /// <summary>Creates a renderer for <paramref name="soil"/>, meshed by <paramref name="mesher"/>.</summary>
    public SoilRenderer(ISoilVolume soil, ISoilMesher mesher, int maxChunksPerFrame = DefaultMaxChunksPerFrame)
    {
        ArgumentNullException.ThrowIfNull(soil);
        ArgumentNullException.ThrowIfNull(mesher);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxChunksPerFrame);
        _soil = soil;
        _mesher = mesher;
        MaxChunksPerFrame = maxChunksPerFrame;
    }

    /// <summary>The most dirty chunks rebuilt in one frame.</summary>
    public int MaxChunksPerFrame { get; }

    /// <summary>Chunk meshes built in the last <see cref="AddInstances"/> call (all of them on a new device).</summary>
    public int ChunksRebuiltLastFrame { get; private set; }

    /// <summary>Dirty chunks waiting to be rebuilt in a later frame.</summary>
    public int PendingChunks => _pending.Count;

    /// <summary>
    /// Deletes every chunk mesh from the device it was uploaded to (e.g. when the scene switches to other soil). The
    /// next <see cref="AddInstances"/> uploads them again.
    /// </summary>
    public void Release()
    {
        if (_owner is not null)
        {
            foreach (var handle in _handles.Values)
            {
                _owner.DeleteMesh(handle);
            }
        }

        _handles.Clear();
        _pending.Clear();
        _owner = null;
    }

    /// <summary>
    /// Rebuilds what changed (see <see cref="SoilRenderer"/>), then appends one instance per chunk, placed with the
    /// identity matrix (chunk meshes are in world coordinates).
    /// </summary>
    public void AddInstances(IGraphicsDevice graphics, InstanceBatch batch)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(batch);
        if (!ReferenceEquals(_owner, graphics))
        {
            // A full build covers every change so far.
            _soil.ConsumeDirtyChunks();
            _pending.Clear();
            _handles.Clear();
            var all = _soil.Chunks;
            for (var k = 0; k < all.Count; k++)
            {
                _handles.Add(all[k], graphics.CreateMesh(_mesher.Build(all[k])));
            }

            _owner = graphics;
            ChunksRebuiltLastFrame = _handles.Count;
        }
        else
        {
            var dirty = _soil.ConsumeDirtyChunks();
            for (var k = 0; k < dirty.Count; k++)
            {
                if (!_pending.Contains(dirty[k]))
                {
                    _pending.Add(dirty[k]);
                }
            }

            var count = Math.Min(MaxChunksPerFrame, _pending.Count);
            for (var k = 0; k < count; k++)
            {
                var chunk = _pending[k];
                graphics.UpdateMesh(_handles[chunk], _mesher.Build(chunk));
            }

            _pending.RemoveRange(0, count);
            ChunksRebuiltLastFrame = count;
        }

        // Indexed loops: drawing allocates nothing per frame.
        var chunks = _soil.Chunks;
        for (var k = 0; k < chunks.Count; k++)
        {
            batch.Add(_handles[chunks[k]], Matrix4x4.Identity);
        }
    }
}
