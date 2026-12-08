namespace Bagger.Core.Graphics;

/// <summary>
/// Bookkeeping for a graphics backend: assigns stable mesh handles, keeps each mesh's CPU-side data so
/// GPU resources can be recreated after a context loss, and computes <see cref="RenderStats"/>.
/// </summary>
public sealed class MeshRegistry
{
    private readonly Dictionary<int, Mesh> _meshes = [];
    private int _nextHandle = 1;

    /// <summary>Number of registered meshes.</summary>
    public int Count => _meshes.Count;

    /// <summary>Registered meshes by handle, in handle order.</summary>
    public IEnumerable<KeyValuePair<int, Mesh>> Entries => _meshes.OrderBy(entry => entry.Key);

    /// <summary>Registers <paramref name="mesh"/> and returns its new handle (handles start at 1 and are never reused).</summary>
    public int Add(Mesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var handle = _nextHandle++;
        _meshes.Add(handle, mesh);
        return handle;
    }

    /// <summary>Registers <paramref name="mesh"/> under the existing <paramref name="handle"/> and returns the mesh it replaces.</summary>
    public Mesh Replace(int handle, Mesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var old = Get(handle);
        _meshes[handle] = mesh;
        return old;
    }

    /// <summary>Unregisters a mesh. Returns false if the handle is unknown (e.g. already removed).</summary>
    public bool Remove(int handle) => _meshes.Remove(handle);

    /// <summary>The mesh registered under <paramref name="handle"/>.</summary>
    public Mesh Get(int handle) =>
        _meshes.TryGetValue(handle, out var mesh) ? mesh : throw UnknownHandle(handle);

    /// <summary>
    /// Stats for drawing <paramref name="batch"/> with one draw call per instance. Throws if the batch
    /// references a mesh that is not registered, so bad handles fail before reaching the GPU.
    /// </summary>
    public RenderStats Measure(InstanceBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        var triangles = 0;
        foreach (var handle in batch.MeshHandles)
        {
            triangles += Get(handle).TriangleCount;
        }

        return new RenderStats(batch.Count, triangles);
    }

    private static ArgumentException UnknownHandle(int handle) => new($"Unknown mesh handle {handle}.", nameof(handle));
}
