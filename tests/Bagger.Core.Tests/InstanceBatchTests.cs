using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class InstanceBatchTests
{
    [TestMethod]
    public void Add_LaysOutSixteenFloatsPerInstanceInMatrixOrder()
    {
        var batch = new InstanceBatch();
        var model = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);

        batch.Add(7, Matrix4x4.Identity);
        batch.Add(9, model);

        Assert.AreEqual(16, InstanceBatch.FloatsPerInstance);
        Assert.AreEqual(2, batch.Count);
        CollectionAssert.AreEqual(new[] { 7, 9 }, batch.MeshHandles.ToArray());
        Assert.HasCount(32, batch.ModelMatrices.ToArray());
        CollectionAssert.AreEqual(Enumerable.Range(1, 16).Select(i => (float)i).ToArray(), batch.ModelMatrices[16..].ToArray());
    }

    [TestMethod]
    public void AddRange_AppendsTheOtherBatchInOrderAndGrows()
    {
        var batch = new InstanceBatch(1);
        batch.Add(3, Matrix4x4.Identity);
        var other = new InstanceBatch();
        other.Add(9, Matrix4x4.CreateTranslation(1, 2, 3));
        other.Add(2, Matrix4x4.CreateScale(2));

        batch.AddRange(other);

        CollectionAssert.AreEqual(new[] { 3, 9, 2 }, batch.MeshHandles.ToArray());
        Assert.AreEqual(Matrix4x4.CreateTranslation(1, 2, 3), batch.GetModelMatrix(1));
        Assert.AreEqual(Matrix4x4.CreateScale(2), batch.GetModelMatrix(2));
        Assert.AreEqual(2, other.Count, "The other batch is unchanged.");
        Assert.ThrowsExactly<ArgumentNullException>(() => batch.AddRange(null!));
    }

    [TestMethod]
    public void Add_PutsTranslationAtFloats12To14()
    {
        var batch = new InstanceBatch();

        batch.Add(1, Matrix4x4.CreateTranslation(3, 4, 5));

        CollectionAssert.AreEqual(new[] { 3f, 4f, 5f, 1f }, batch.ModelMatrices[12..16].ToArray());
    }

    [TestMethod]
    public void Add_GrowsBeyondInitialCapacity()
    {
        var batch = new InstanceBatch(capacity: 1);

        for (var i = 0; i < 5; i++)
        {
            batch.Add(i, Matrix4x4.CreateTranslation(i, 0, 0));
        }

        Assert.AreEqual(5, batch.Count);
        Assert.AreEqual(4f, batch.GetModelMatrix(4).M41);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, batch.MeshHandles.ToArray());
    }

    [TestMethod]
    public void Clear_EmptiesTheBatch()
    {
        var batch = new InstanceBatch();
        batch.Add(1, Matrix4x4.Identity);

        batch.Clear();

        Assert.AreEqual(0, batch.Count);
        Assert.IsTrue(batch.MeshHandles.IsEmpty);
        Assert.IsTrue(batch.ModelMatrices.IsEmpty);
    }

    [TestMethod]
    public void SortByMesh_GroupsByMeshAndIsStable()
    {
        var batch = new InstanceBatch();
        batch.Add(2, Matrix4x4.CreateTranslation(1, 0, 0));
        batch.Add(1, Matrix4x4.CreateTranslation(2, 0, 0));
        batch.Add(2, Matrix4x4.CreateTranslation(3, 0, 0));
        batch.Add(1, Matrix4x4.CreateTranslation(4, 0, 0));

        batch.SortByMesh();

        CollectionAssert.AreEqual(new[] { 1, 1, 2, 2 }, batch.MeshHandles.ToArray());
        float[] xs = [.. Enumerable.Range(0, batch.Count).Select(i => batch.GetModelMatrix(i).M41)];
        CollectionAssert.AreEqual(new[] { 2f, 4f, 1f, 3f }, xs);
    }

    [TestMethod]
    public void Constructor_RejectsNonPositiveCapacity()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new InstanceBatch(0));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(1)]
    public void GetModelMatrix_RejectsOutOfRangeIndex(int index)
    {
        var batch = new InstanceBatch();
        batch.Add(1, Matrix4x4.Identity);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => batch.GetModelMatrix(index));
    }
}
