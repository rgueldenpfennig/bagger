using System.Numerics;
using System.Runtime.InteropServices;

namespace Bagger.Core.Graphics;

/// <summary>
/// Reusable per-frame list of mesh instances, laid out for a single interop call: mesh handles in one
/// array and model matrices (<see cref="FloatsPerInstance"/> floats each, System.Numerics memory order
/// M11, M12, …, M44) in a parallel array. Clear and refill it every frame; it does not allocate once
/// its capacity is reached.
/// </summary>
public sealed class InstanceBatch
{
    /// <summary>Floats per instance in <see cref="ModelMatrices"/> (one 4×4 matrix).</summary>
    public const int FloatsPerInstance = 16;

    private int[] _meshes;
    private Matrix4x4[] _matrices;

    /// <summary>Creates an empty batch with room for <paramref name="capacity"/> instances.</summary>
    public InstanceBatch(int capacity = 16)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _meshes = new int[capacity];
        _matrices = new Matrix4x4[capacity];
    }

    /// <summary>Number of instances in the batch.</summary>
    public int Count { get; private set; }

    /// <summary>Mesh handle of each instance.</summary>
    public ReadOnlySpan<int> MeshHandles => _meshes.AsSpan(0, Count);

    /// <summary>Model matrix of each instance, <see cref="FloatsPerInstance"/> floats per instance.</summary>
    public ReadOnlySpan<float> ModelMatrices => MemoryMarshal.Cast<Matrix4x4, float>(_matrices.AsSpan(0, Count));

    /// <summary>Appends an instance of <paramref name="mesh"/> placed by <paramref name="model"/>.</summary>
    public void Add(int mesh, in Matrix4x4 model)
    {
        if (Count == _meshes.Length)
        {
            Array.Resize(ref _meshes, Count * 2);
            Array.Resize(ref _matrices, Count * 2);
        }

        _meshes[Count] = mesh;
        _matrices[Count] = model;
        Count++;
    }

    /// <summary>Appends every instance of <paramref name="other"/>, in its order.</summary>
    public void AddRange(InstanceBatch other)
    {
        ArgumentNullException.ThrowIfNull(other);
        for (var i = 0; i < other.Count; i++)
        {
            Add(other._meshes[i], other._matrices[i]);
        }
    }

    /// <summary>Model matrix of instance <paramref name="index"/>.</summary>
    public Matrix4x4 GetModelMatrix(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        return _matrices[index];
    }

    /// <summary>Removes all instances (keeps the capacity).</summary>
    public void Clear() => Count = 0;

    /// <summary>
    /// Orders instances by mesh handle so the backend switches meshes as rarely as possible. Stable:
    /// instances of the same mesh keep their relative order. Insertion sort: batches are small and
    /// usually already sorted, and it does not allocate.
    /// </summary>
    public void SortByMesh()
    {
        for (var i = 1; i < Count; i++)
        {
            var mesh = _meshes[i];
            var matrix = _matrices[i];
            var j = i - 1;
            while (j >= 0 && _meshes[j] > mesh)
            {
                _meshes[j + 1] = _meshes[j];
                _matrices[j + 1] = _matrices[j];
                j--;
            }

            _meshes[j + 1] = mesh;
            _matrices[j + 1] = matrix;
        }
    }
}
