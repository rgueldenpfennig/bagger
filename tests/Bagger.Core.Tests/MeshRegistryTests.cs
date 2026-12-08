using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class MeshRegistryTests
{
    private static readonly Mesh Box = new MeshBuilder().AddBox(Vector3.Zero, Vector3.One, Vector3.One).Build();
    private static readonly Mesh Triangle = new MeshBuilder().AddTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.One).Build();

    [TestMethod]
    public void Add_AssignsIncreasingHandlesStartingAtOne()
    {
        var registry = new MeshRegistry();

        Assert.AreEqual(1, registry.Add(Box));
        Assert.AreEqual(2, registry.Add(Triangle));
        Assert.AreEqual(2, registry.Count);
        Assert.AreSame(Triangle, registry.Get(2));
    }

    [TestMethod]
    public void Replace_KeepsTheHandleAndReturnsTheOldMesh()
    {
        var registry = new MeshRegistry();
        var handle = registry.Add(Box);

        Assert.AreSame(Box, registry.Replace(handle, Triangle));
        Assert.AreSame(Triangle, registry.Get(handle));
        Assert.AreEqual(1, registry.Count);
        Assert.ThrowsExactly<ArgumentException>(() => registry.Replace(99, Box));
        Assert.ThrowsExactly<ArgumentNullException>(() => registry.Replace(handle, null!));
    }

    [TestMethod]
    public void Remove_DoesNotReuseHandles()
    {
        var registry = new MeshRegistry();
        var first = registry.Add(Box);

        Assert.IsTrue(registry.Remove(first));
        Assert.IsFalse(registry.Remove(first));
        Assert.AreEqual(2, registry.Add(Box));
        Assert.ThrowsExactly<ArgumentException>(() => registry.Get(first));
    }

    [TestMethod]
    public void Entries_ListsLiveMeshesInHandleOrder()
    {
        var registry = new MeshRegistry();
        registry.Add(Box);
        var removed = registry.Add(Triangle);
        registry.Add(Triangle);
        registry.Remove(removed);

        CollectionAssert.AreEqual(new[] { 1, 3 }, registry.Entries.Select(e => e.Key).ToArray());
    }

    [TestMethod]
    public void Measure_CountsOneDrawCallPerInstanceAndSumsTriangles()
    {
        var registry = new MeshRegistry();
        var box = registry.Add(Box);
        var triangle = registry.Add(Triangle);
        var batch = new InstanceBatch();
        batch.Add(box, Matrix4x4.Identity);
        batch.Add(box, Matrix4x4.Identity);
        batch.Add(triangle, Matrix4x4.Identity);

        var stats = registry.Measure(batch);

        Assert.AreEqual(new RenderStats(3, 25), stats);
    }

    [TestMethod]
    public void Measure_RejectsUnknownHandle()
    {
        var batch = new InstanceBatch();
        batch.Add(42, Matrix4x4.Identity);

        Assert.ThrowsExactly<ArgumentException>(() => new MeshRegistry().Measure(batch));
    }

    [TestMethod]
    public void RenderStats_AddSumsComponents()
    {
        var sum = RenderStats.Add(new RenderStats(1, 10), new RenderStats(2, 20));

        Assert.AreEqual(new RenderStats(3, 30), sum);
    }

    [TestMethod]
    public void SceneLighting_NormalizesDirectionAndShadesLambert()
    {
        var lighting = new SceneLighting(new Vector3(0, -2, 0), new Vector3(0.6f), new Vector3(0.4f), new Vector3(0.4f));

        Assert.AreEqual(-Vector3.UnitY, lighting.LightDirection);
        Assert.AreEqual(new Vector3(1f), lighting.Shade(Vector3.UnitY));
        Assert.AreEqual(new Vector3(0.4f), lighting.Shade(-Vector3.UnitY));
        Assert.AreEqual(new Vector3(0.4f), lighting.Shade(Vector3.UnitX));
    }

    [TestMethod]
    public void SceneLighting_HemisphericAmbient_UpIsSkyDownIsGroundHorizontalIsMidpoint()
    {
        var sky = new Vector3(0.4f, 0.5f, 0.6f);
        var ground = new Vector3(0.2f, 0.1f, 0f);
        // The light shines straight up from below the ground, so it never reaches the normals tested here.
        var lighting = new SceneLighting(Vector3.UnitY, Vector3.One, sky, ground);

        Assert.AreEqual(sky, lighting.Shade(Vector3.UnitY));
        Assert.AreEqual(sky, lighting.Ambient(Vector3.UnitY));
        Assert.AreEqual(ground, lighting.Ambient(-Vector3.UnitY));
        foreach (var horizontal in (Vector3[])[Vector3.UnitX, -Vector3.UnitZ, Vector3.Normalize(new Vector3(1, 0, 1))])
        {
            AssertClose(new Vector3(0.3f, 0.3f, 0.3f), lighting.Shade(horizontal), $"Horizontal {horizontal}");
        }

        // 60° above the horizon: n.y = 0.5 → three quarters of the way from ground to sky.
        AssertClose(new Vector3(0.35f, 0.4f, 0.45f), lighting.Ambient(new Vector3(MathF.Sqrt(0.75f), 0.5f, 0)), "60° up");
    }

    [TestMethod]
    public void SceneLighting_Shade_AddsTheSunToTheHemisphericAmbient()
    {
        var lighting = new SceneLighting(new Vector3(1, 0, 0), new Vector3(0.5f), new Vector3(0.4f), new Vector3(0.2f));

        AssertClose(new Vector3(0.8f), lighting.Shade(-Vector3.UnitX), "Facing the sun: midpoint ambient + full light.");
        AssertClose(new Vector3(0.3f), lighting.Shade(Vector3.UnitX), "Facing away: ambient only.");
        AssertClose(new Vector3(0.2f), lighting.Shade(-Vector3.UnitY), "Facing down: ground only.");
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, string message) =>
        Assert.IsLessThan(1e-6f, Vector3.Distance(expected, actual), $"{message}: expected {expected}, got {actual}.");

    [TestMethod]
    public void SceneLighting_RejectsZeroOrNonFiniteDirection()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SceneLighting(Vector3.Zero, Vector3.One, Vector3.Zero, Vector3.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SceneLighting(new Vector3(float.NaN), Vector3.One, Vector3.Zero, Vector3.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SceneLighting(new Vector3(float.PositiveInfinity, 0, 0), Vector3.One, Vector3.Zero, Vector3.Zero));
    }
}
