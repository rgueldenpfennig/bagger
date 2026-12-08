using System.Numerics;
using Bagger.Core.Excavators;
using Bagger.Core.Soil;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ToolShapeTests
{
    private const float Tolerance = 1e-5f;

    private static void AssertSpan(IToolShape shape, float x, float z, float bottom, float top)
    {
        Assert.IsTrue(shape.TryGetVerticalSpan(x, z, out var b, out var t), $"The line through ({x}, {z}) should hit.");
        Assert.AreEqual(bottom, b, Tolerance, "bottom");
        Assert.AreEqual(top, t, Tolerance, "top");
    }

    [TestMethod]
    public void AxisAlignedBox_HasItsCornersAsBoundsAndContainsItsInside()
    {
        var box = OrientedBox.AxisAligned(new Vector3(-1, 0, 2), new Vector3(1, 3, 4));

        Assert.AreEqual(new BoundingBox(new Vector3(-1, 0, 2), new Vector3(1, 3, 4)), box.Bounds);
        Assert.IsTrue(box.Contains(new Vector3(0, 1.5f, 3)));
        Assert.IsTrue(box.Contains(new Vector3(1, 3, 4)), "The surface counts.");
        Assert.IsFalse(box.Contains(new Vector3(1.1f, 1, 3)));
        Assert.IsFalse(box.Contains(new Vector3(0, -0.1f, 3)));
        Assert.IsFalse(box.Contains(new Vector3(0, 1, 4.1f)));
    }

    [TestMethod]
    public void AxisAlignedBox_VerticalSpanIsItsHeightInsideAndNothingOutside()
    {
        var box = OrientedBox.AxisAligned(new Vector3(-1, 0, 2), new Vector3(1, 3, 4));

        AssertSpan(box, 0.5f, 3, 0, 3);
        Assert.IsFalse(box.TryGetVerticalSpan(1.5f, 3, out _, out _));
        Assert.IsFalse(box.TryGetVerticalSpan(0, 5, out _, out _));
    }

    [TestMethod]
    public void TiltedBox_VerticalSpanFollowsItsSlantedFaces()
    {
        // 2 m × 2 m × 2 m, turned 45° about Z: a diamond in the XY plane with corners at (±√2, 0) and (0, ±√2).
        var box = new OrientedBox(Vector3.Zero, Vector3.One, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4));
        var r = MathF.Sqrt(2);

        AssertSpan(box, 0, 0, -r, r);
        AssertSpan(box, 0.5f, 0.9f, -(r - 0.5f), r - 0.5f);
        Assert.IsFalse(box.TryGetVerticalSpan(1.5f, 0, out _, out _));
        Assert.IsFalse(box.TryGetVerticalSpan(0, 1.1f, out _, out _), "Beyond the face parallel to the line.");
        Assert.AreEqual(r, box.Bounds.Max.X, Tolerance);
        Assert.AreEqual(-r, box.Bounds.Min.Y, Tolerance);
        Assert.AreEqual(1f, box.Bounds.Max.Z, Tolerance);
        Assert.IsTrue(box.Contains(new Vector3(0, 1.3f, 0)));
        Assert.IsFalse(box.Contains(new Vector3(1, 1, 0)));
    }

    [TestMethod]
    public void Transform_MovesTheBoxRigidlyIntoTheTargetFrame()
    {
        // A tool-frame box (itself turned 30° about Z) carried by a frame turned 90° about Y and moved to (5, 1, -2).
        var local = new OrientedBox(new Vector3(1, 0.5f, 0), new Vector3(0.6f, 0.2f, 0.4f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6));
        var frame = Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(5, 1, -2);

        var world = local.Transform(frame);

        Assert.AreEqual(local.HalfExtents, world.HalfExtents);
        var center = Vector3.Transform(local.Center, frame);
        Assert.AreEqual(center.X, world.Center.X, Tolerance);
        Assert.AreEqual(center.Y, world.Center.Y, Tolerance);
        Assert.AreEqual(center.Z, world.Center.Z, Tolerance);
        foreach (var point in new[] { new Vector3(1.5f, 0.6f, 0.3f), new Vector3(0.5f, 0.4f, -0.3f), new Vector3(1.7f, 0.5f, 0), new Vector3(1, 0.75f, 0) })
        {
            Assert.AreEqual(local.Contains(point), world.Contains(Vector3.Transform(point, frame)), $"{point}");
        }
    }

    [TestMethod]
    public void VerticalCapsule_SpanIncludesTheRoundedEnds()
    {
        var capsule = new Capsule(new Vector3(0, 1, 0), new Vector3(0, 3, 0), 0.5f);

        AssertSpan(capsule, 0, 0, 0.5f, 3.5f);
        AssertSpan(capsule, 0.3f, 0, 1 - 0.4f, 3 + 0.4f);
        Assert.IsFalse(capsule.TryGetVerticalSpan(0.6f, 0, out _, out _));
        Assert.AreEqual(new BoundingBox(new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 3.5f, 0.5f)), capsule.Bounds);
    }

    [TestMethod]
    public void HorizontalCapsule_SpanIsTheCylinderOrTheEndSphere()
    {
        var capsule = new Capsule(new Vector3(-2, 0, 0), new Vector3(2, 0, 0), 1f);

        AssertSpan(capsule, 0, 0, -1, 1);
        AssertSpan(capsule, 1, 0.6f, -0.8f, 0.8f);
        AssertSpan(capsule, 2.6f, 0, -0.8f, 0.8f);
        Assert.IsFalse(capsule.TryGetVerticalSpan(3.1f, 0, out _, out _));
        Assert.IsFalse(capsule.TryGetVerticalSpan(0, 1.1f, out _, out _));
    }

    [TestMethod]
    public void SlantedCapsule_SpanMatchesItsContainedPoints()
    {
        var capsule = new Capsule(new Vector3(-1, -1, 0.2f), new Vector3(1, 1.5f, -0.3f), 0.4f);

        foreach (var (x, z) in new[] { (0f, 0f), (0.8f, -0.2f), (-1.2f, 0.3f), (0.3f, 0.2f) })
        {
            Assert.IsTrue(capsule.TryGetVerticalSpan(x, z, out var bottom, out var top), $"({x}, {z})");
            Assert.IsTrue(capsule.Contains(new Vector3(x, bottom + 1e-3f, z)), $"Just above the bottom at ({x}, {z}).");
            Assert.IsTrue(capsule.Contains(new Vector3(x, top - 1e-3f, z)), $"Just below the top at ({x}, {z}).");
            Assert.IsFalse(capsule.Contains(new Vector3(x, bottom - 1e-2f, z)), $"Below the bottom at ({x}, {z}).");
            Assert.IsFalse(capsule.Contains(new Vector3(x, top + 1e-2f, z)), $"Above the top at ({x}, {z}).");
        }

        Assert.IsFalse(capsule.TryGetVerticalSpan(2, -2, out _, out _));
    }

    [TestMethod]
    public void PointCapsule_IsASphere()
    {
        var sphere = new Capsule(new Vector3(1, 2, 3), new Vector3(1, 2, 3), 1);

        AssertSpan(sphere, 1, 3, 1, 3);
        Assert.IsTrue(sphere.Contains(new Vector3(1, 2.9f, 3)));
        Assert.IsFalse(sphere.Contains(new Vector3(1, 3.1f, 3)));
        Assert.IsFalse(sphere.TryGetVerticalSpan(2.1f, 3, out _, out _));
    }

    [TestMethod]
    public void Capsule_ContainsPointsNearItsAxisOnly()
    {
        var capsule = new Capsule(Vector3.Zero, new Vector3(0, 0, 4), 1);

        Assert.IsTrue(capsule.Contains(new Vector3(0.9f, 0, 2)));
        Assert.IsTrue(capsule.Contains(new Vector3(0, 0, -0.9f)), "Inside the end sphere.");
        Assert.IsFalse(capsule.Contains(new Vector3(0.7f, 0.75f, 2)));
        Assert.IsFalse(capsule.Contains(new Vector3(0, 0, 5.1f)));
    }
}
