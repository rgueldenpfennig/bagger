using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class SoilRendererTests
{
    // 2 × 2 chunks of 4 × 4 cells at 1 m spacing: chunk (0, 0) spans x, z ∈ [−4, 0].
    private static readonly HeightfieldLayout Small = new(8, 1f, 4, -4f);

    // Lowers the single sample at (x, z) by half a meter; dirties only the chunks meshing it and its neighbors.
    private static void Dig(HeightfieldSoil soil, float x, float z) =>
        soil.Remove(OrientedBox.AxisAligned(new Vector3(x - 0.1f, -0.5f, z - 0.1f), new Vector3(x + 0.1f, 1, z + 0.1f)), 100);

    private static (HeightfieldSoil Soil, SoilRenderer Renderer, FakeGraphicsDevice Graphics, InstanceBatch Batch) Create(int maxChunksPerFrame = 8)
    {
        var soil = new HeightfieldSoil(Small);
        return (soil, new SoilRenderer(soil, new HeightfieldMesher(soil), maxChunksPerFrame), new FakeGraphicsDevice(), new InstanceBatch());
    }

    [TestMethod]
    public void FirstFrame_UploadsEveryChunkAndDrawsThemInChunkOrder()
    {
        var (_, renderer, graphics, batch) = Create();

        renderer.AddInstances(graphics, batch);

        Assert.AreEqual(4, graphics.Meshes.Count);
        Assert.AreEqual(4, renderer.ChunksRebuiltLastFrame);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, batch.MeshHandles.ToArray());
        Assert.AreEqual(Matrix4x4.Identity, batch.GetModelMatrix(3));
        Assert.AreEqual(new Vector3(0, 0, 0), graphics.Meshes[4].GetPosition(0), "Chunk (1, 1) is the last.");
    }

    [TestMethod]
    public void UnchangedSoil_RebuildsNothing()
    {
        var (_, renderer, graphics, batch) = Create();
        renderer.AddInstances(graphics, batch);
        batch.Clear();

        renderer.AddInstances(graphics, batch);

        Assert.AreEqual(0, renderer.ChunksRebuiltLastFrame);
        Assert.IsEmpty(graphics.UpdatedMeshes);
        Assert.AreEqual(4, batch.Count);
    }

    [TestMethod]
    public void EditsBeforeTheFirstFrame_AreCoveredByTheFullBuild()
    {
        var (soil, renderer, graphics, batch) = Create();
        Dig(soil, -2, -2);

        renderer.AddInstances(graphics, batch);
        renderer.AddInstances(graphics, batch);

        Assert.AreEqual(0, renderer.ChunksRebuiltLastFrame);
        Assert.AreEqual(-0.5f, graphics.Meshes[1].GetPosition(12).Y, "The first build has the hole.");
    }

    [TestMethod]
    public void DirtyChunks_AreReuploadedUnderTheirHandles()
    {
        var (soil, renderer, graphics, batch) = Create();
        renderer.AddInstances(graphics, batch);

        Dig(soil, 2, -2); // inside chunk (1, 0)
        renderer.AddInstances(graphics, batch);

        Assert.AreEqual(1, renderer.ChunksRebuiltLastFrame);
        CollectionAssert.AreEqual(new[] { 2 }, graphics.UpdatedMeshes);
        Assert.AreEqual(-0.5f, graphics.Meshes[2].GetPosition(12).Y);
        Assert.AreEqual(4, graphics.Meshes.Count, "No new meshes.");
    }

    [TestMethod]
    public void ManyDirtyChunks_AreSpreadOverFramesOldestFirst()
    {
        var (soil, renderer, graphics, batch) = Create(maxChunksPerFrame: 1);
        renderer.AddInstances(graphics, batch);

        Dig(soil, 0, 0); // the corner shared by all four chunks
        renderer.AddInstances(graphics, batch);
        Assert.AreEqual(1, renderer.ChunksRebuiltLastFrame);
        Assert.AreEqual(3, renderer.PendingChunks);

        Dig(soil, -3, -3); // chunk (0, 0) again: already rebuilt, queued once more
        Dig(soil, 3, 3); // chunk (1, 1): already waiting
        renderer.AddInstances(graphics, batch);
        renderer.AddInstances(graphics, batch);
        renderer.AddInstances(graphics, batch);
        renderer.AddInstances(graphics, batch);
        renderer.AddInstances(graphics, batch);

        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 1 }, graphics.UpdatedMeshes);
        Assert.AreEqual(0, renderer.ChunksRebuiltLastFrame);
        Assert.AreEqual(0, renderer.PendingChunks);
    }

    [TestMethod]
    public void NewDevice_RebuildsEverythingThere()
    {
        var (soil, renderer, graphics, batch) = Create(maxChunksPerFrame: 1);
        renderer.AddInstances(graphics, batch);
        Dig(soil, 0, 0);
        var other = new FakeGraphicsDevice();

        renderer.AddInstances(other, batch);

        Assert.AreEqual(4, other.Meshes.Count);
        Assert.AreEqual(4, renderer.ChunksRebuiltLastFrame);
        Assert.AreEqual(0, renderer.PendingChunks);
    }

    [TestMethod]
    public void Release_DeletesTheChunkMeshesAndUploadsThemAgainNextFrame()
    {
        var (soil, renderer, graphics, batch) = Create(maxChunksPerFrame: 1);
        renderer.AddInstances(graphics, batch);
        Dig(soil, 0, 0);
        renderer.AddInstances(graphics, batch);

        renderer.Release();

        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, graphics.DeletedMeshes);
        Assert.IsEmpty(graphics.Meshes);
        Assert.AreEqual(0, renderer.PendingChunks);
        renderer.AddInstances(graphics, batch);
        Assert.AreEqual(4, graphics.Meshes.Count, "Uploaded again under new handles.");
        Assert.AreEqual(4, renderer.ChunksRebuiltLastFrame);
    }

    [TestMethod]
    public void Release_BeforeTheFirstFrame_DoesNothing()
    {
        var (_, renderer, graphics, batch) = Create();

        renderer.Release();
        renderer.AddInstances(graphics, batch);

        Assert.IsEmpty(graphics.DeletedMeshes);
        Assert.AreEqual(4, graphics.Meshes.Count);
    }

    [TestMethod]
    public void Constructor_RejectsMissingPartsAndNoChunksPerFrame()
    {
        var soil = new HeightfieldSoil(Small);
        var mesher = new HeightfieldMesher(soil);
        var renderer = new SoilRenderer(soil, mesher);

        Assert.AreEqual(SoilRenderer.DefaultMaxChunksPerFrame, renderer.MaxChunksPerFrame);
        Assert.ThrowsExactly<ArgumentNullException>(() => new SoilRenderer(null!, mesher));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SoilRenderer(soil, null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SoilRenderer(soil, mesher, 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => renderer.AddInstances(null!, new InstanceBatch()));
        Assert.ThrowsExactly<ArgumentNullException>(() => renderer.AddInstances(new FakeGraphicsDevice(), null!));
    }
}
