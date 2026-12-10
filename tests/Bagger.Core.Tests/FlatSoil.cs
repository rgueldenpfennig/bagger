using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

/// <summary>An <see cref="ISoilVolume"/> that is not a heightfield (it only forwards to one), for scene wiring tests.</summary>
internal sealed class FlatSoil : ISoilVolume
{
    private readonly HeightfieldSoil _inner = new();

    public BoundingBox Bounds => _inner.Bounds;

    public double TotalVolume => _inner.TotalVolume;

    public IReadOnlyList<SoilChunkId> Chunks => _inner.Chunks;

    public float SurfaceHeight(float x, float z) => _inner.SurfaceHeight(x, z);

    public bool IsSolid(Vector3 point) => _inner.IsSolid(point);

    public bool Raycast(SoilRay ray, float maxDistance, out SoilHit hit) => _inner.Raycast(ray, maxDistance, out hit);

    public double VolumeInside(IToolShape shape) => _inner.VolumeInside(shape);

    public double Remove(IToolShape shape, double maxVolume) => _inner.Remove(shape, maxVolume);

    public double Deposit(Vector3 position, double volume) => _inner.Deposit(position, volume);

    public bool IsSettled => _inner.IsSettled;

    public int Settle(int budget) => _inner.Settle(budget);

    public IReadOnlyList<SoilChunkId> ConsumeDirtyChunks() => _inner.ConsumeDirtyChunks();
}
