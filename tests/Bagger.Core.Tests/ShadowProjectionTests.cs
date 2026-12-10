using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ShadowProjectionTests
{
    // The scene's sun (GameScene.Lighting) and a box about the size of the tracked excavator at the spawn point.
    private static readonly Vector3 Sun = new(-0.5f, -1f, 0.4f);
    private static readonly Vector3 CasterMin = new(-3.5f, 0f, -1.6f);
    private static readonly Vector3 CasterMax = new(5.5f, 3.4f, 1.6f);

    [TestMethod]
    public void Orthographic_MapsTheBoxToTheNdcCube()
    {
        var projection = GlProjection.Orthographic(-2, 6, -1, 3, 0.5f, 10.5f);

        AssertClose(new Vector3(-1, -1, -1), Ndc(new Vector3(-2, -1, -0.5f), projection), 1e-6f);
        AssertClose(new Vector3(1, 1, 1), Ndc(new Vector3(6, 3, -10.5f), projection), 1e-6f);
        AssertClose(new Vector3(0, 0, 0), Ndc(new Vector3(2, 1, -5.5f), projection), 1e-6f);
    }

    [TestMethod]
    public void Orthographic_AllowsANearPlaneBehindTheEye()
    {
        var projection = GlProjection.Orthographic(-1, 1, -1, 1, -4, 4);

        Assert.AreEqual(-1f, Ndc(new Vector3(0, 0, 4), projection).Z, 1e-6f);
        Assert.AreEqual(1f, Ndc(new Vector3(0, 0, -4), projection).Z, 1e-6f);
    }

    [TestMethod]
    [DataRow(1f, 1f, 0f, 1f, 0f, 1f)]
    [DataRow(0f, 1f, 2f, 1f, 0f, 1f)]
    [DataRow(0f, 1f, 0f, 1f, 3f, 3f)]
    [DataRow(float.NaN, 1f, 0f, 1f, 0f, 1f)]
    [DataRow(0f, float.PositiveInfinity, 0f, 1f, 0f, 1f)]
    [DataRow(-3e38f, 3e38f, 0f, 1f, 0f, 1f)]
    public void Orthographic_RejectsEmptyOrInfiniteRanges(float left, float right, float bottom, float top, float near, float far) =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GlProjection.Orthographic(left, right, bottom, top, near, far));

    [TestMethod]
    public void Settings_Default_Is1024WithPcfBiases()
    {
        var settings = ShadowSettings.Default;

        Assert.IsTrue(settings.Enabled);
        Assert.AreEqual(1024, settings.Resolution);
        Assert.AreEqual(0.01f, settings.DepthBias);
        Assert.AreEqual(1.5f, settings.NormalOffset);
        Assert.IsFalse(default(ShadowSettings).Enabled, "Zeroed settings draw no shadows.");
    }

    [TestMethod]
    [DataRow(ShadowSettings.MinResolution - 1, 0f, 0f)]
    [DataRow(ShadowSettings.MaxResolution + 1, 0f, 0f)]
    [DataRow(1024, -0.1f, 0f)]
    [DataRow(1024, float.NaN, 0f)]
    [DataRow(1024, 0f, -1f)]
    [DataRow(1024, 0f, float.PositiveInfinity)]
    public void Settings_RejectBadValues(int resolution, float depthBias, float normalOffset) =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ShadowSettings(true, resolution, depthBias, normalOffset));

    [TestMethod]
    public void Settings_AcceptTheLimitsAndNoBias()
    {
        Assert.AreEqual(ShadowSettings.MinResolution, new ShadowSettings(true, ShadowSettings.MinResolution, 0, 0).Resolution);
        Assert.AreEqual(ShadowSettings.MaxResolution, new ShadowSettings(false, ShadowSettings.MaxResolution, 0, 0).Resolution);
    }

    [TestMethod]
    public void LightView_LooksAlongTheLight()
    {
        var view = ShadowProjection.LightView(Sun);

        var forward = Vector3.TransformNormal(Vector3.Normalize(Sun), view);

        AssertClose(-Vector3.UnitZ, forward, 1e-5f);
        Assert.AreEqual(Vector3.Zero, Vector3.Transform(Vector3.Zero, view), "The eye is the world origin: a pure rotation.");
    }

    [TestMethod]
    public void LightView_HandlesAVerticalLight()
    {
        var view = ShadowProjection.LightView(-Vector3.UnitY);

        AssertClose(-Vector3.UnitZ, Vector3.TransformNormal(-Vector3.UnitY, view), 1e-5f);
        Assert.IsTrue(float.IsFinite(view.M11) && float.IsFinite(view.M22) && float.IsFinite(view.M33));
    }

    [TestMethod]
    public void LightView_RejectsAZeroDirection() =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ShadowProjection.LightView(Vector3.Zero));

    [TestMethod]
    public void Fit_ContainsEveryCasterCornerWithTheMargin()
    {
        var pass = Fit(CasterMin, CasterMax);

        var margin = ShadowProjection.Margin / pass.Size;
        foreach (var corner in Corners(CasterMin, CasterMax))
        {
            var texel = pass.ToShadowMap(corner);
            Assert.IsTrue(texel.X >= margin - 1e-4f && texel.X <= 1 - margin + 1e-4f, $"x {texel.X} of {corner}");
            Assert.IsTrue(texel.Y >= margin - 1e-4f && texel.Y <= 1 - margin + 1e-4f, $"y {texel.Y} of {corner}");
            Assert.IsTrue(texel.Z > 0 && texel.Z < 1, $"depth {texel.Z} of {corner}");
        }
    }

    [TestMethod]
    public void Fit_IsTightAndDoesNotCoverTheWholeGround()
    {
        var pass = Fit(CasterMin, CasterMax);

        Assert.IsLessThan(16f, pass.Size, "About the machine's extent, far less than the 64 m of soil.");
        Assert.IsLessThan(16f, pass.DepthRange);
        Assert.AreEqual(1024, pass.Resolution);
        Assert.AreEqual(pass.Size / 1024, pass.TexelSize);
        Assert.IsLessThan(0.02f, pass.TexelSize, "Under 2 cm per texel.");
    }

    [TestMethod]
    public void Fit_SizeIsAWholeNumberOfSteps()
    {
        var pass = Fit(CasterMin, CasterMax);

        var steps = pass.Size / ShadowProjection.SizeStep;
        Assert.AreEqual(MathF.Round(steps), steps);
    }

    [TestMethod]
    public void Fit_IsDeterministic() =>
        Assert.AreEqual(Fit(CasterMin, CasterMax), Fit(CasterMin, CasterMax));

    [TestMethod]
    [DataRow(0.013f, 0f, 0.007f)]
    [DataRow(3.21f, 0.04f, -7.77f)]
    [DataRow(-20.5f, 0f, 11.111f)]
    public void Fit_SnapsToTexels_SoAFixedWorldPointKeepsItsPlaceInTheTexelGrid(float dx, float dy, float dz)
    {
        var offset = new Vector3(dx, dy, dz);
        var before = Fit(CasterMin, CasterMax);
        var after = Fit(CasterMin + offset, CasterMax + offset);

        // While driving the map keeps its texel size, and a point on the ground stays at the same position within its
        // texel: the map moved by whole texels, so the rasterized shadow edges do not shimmer.
        Assert.AreEqual(before.Size, after.Size);
        var point = new Vector3(1.234f, 0f, -0.567f);
        var a = before.ToShadowMap(point) * before.Resolution;
        var b = after.ToShadowMap(point) * after.Resolution;
        Assert.AreEqual(0f, OffWholeTexels(a.X - b.X), 0.02f);
        Assert.AreEqual(0f, OffWholeTexels(a.Y - b.Y), 0.02f);
    }

    [TestMethod]
    public void Fit_StretchingTheCastersChangesTheSizeRarely()
    {
        // Stretching the casters by up to one step in 1 cm increments crosses at most one step boundary.
        var sizes = new HashSet<float>();
        for (var grow = 0; grow <= 50; grow++)
        {
            sizes.Add(Fit(CasterMin, CasterMax + new Vector3(grow * 0.01f, 0, 0)).Size);
        }

        Assert.IsLessThanOrEqualTo(2, sizes.Count, $"Sizes: {string.Join(", ", sizes)}");
    }

    [TestMethod]
    public void Fit_FollowsTheCasters()
    {
        var far = new Vector3(20, 0, -20);

        var pass = Fit(CasterMin + far, CasterMax + far);

        var center = pass.ToShadowMap(((CasterMin + CasterMax) / 2) + far);
        Assert.AreEqual(0.5f, center.X, 0.05f);
        Assert.AreEqual(0.5f, center.Y, 0.05f);
        var origin = pass.ToShadowMap(Vector3.Zero);
        Assert.IsTrue(origin.X is < 0 or > 1 || origin.Y is < 0 or > 1, $"The origin is outside the map now: {origin}");
    }

    [TestMethod]
    public void Fit_ConvertsTheBiasesToShaderUnits()
    {
        var settings = new ShadowSettings(true, 512, depthBias: 0.02f, normalOffset: 2f);

        var pass = ShadowProjection.Fit(Sun, CasterMin, CasterMax, settings);

        Assert.AreEqual(512, pass.Resolution);
        Assert.AreEqual(0.02f / pass.DepthRange, pass.DepthBias, 1e-7f);
        Assert.AreEqual(2f * pass.Size / 512, pass.NormalOffset, 1e-7f);
    }

    [TestMethod]
    public void Fit_ShadowOfACasterFallsOnTheGroundInsideTheMap()
    {
        var pass = Fit(CasterMin, CasterMax);

        // The ground below the top of the box, where the light ray through it lands: same texel, larger depth.
        var top = new Vector3(0, CasterMax.Y, 0);
        var ground = top + (Vector3.Normalize(Sun) * (CasterMax.Y / -Vector3.Normalize(Sun).Y));
        var a = pass.ToShadowMap(top);
        var b = pass.ToShadowMap(ground);

        Assert.AreEqual(a.X, b.X, 1e-4f);
        Assert.AreEqual(a.Y, b.Y, 1e-4f);
        Assert.IsGreaterThan(a.Z, b.Z);
    }

    [TestMethod]
    public void Fit_RejectsAnEmptyOrInfiniteBoxAndMissingSettings()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fit(CasterMax, CasterMin));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fit(new Vector3(float.NaN), CasterMax));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fit(CasterMin, new Vector3(float.PositiveInfinity)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ShadowProjection.Fit(Sun, CasterMin, CasterMax, default));
    }

    [TestMethod]
    public void Fit_AcceptsAPointCaster()
    {
        var pass = Fit(Vector3.One, Vector3.One);

        Assert.AreEqual(1f, pass.Size, "Two margins, rounded up to whole steps.");
        Assert.IsGreaterThan(0f, pass.DepthRange);
    }

    [TestMethod]
    public void Pass_RejectsBadValues()
    {
        var identity = Matrix4x4.Identity;
        var settings = ShadowSettings.Default;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ShadowPass(identity, identity, 0, 1, 1, settings));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ShadowPass(identity, identity, 64, 0, 1, settings));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ShadowPass(identity, identity, 64, 1, float.NaN, settings));
    }

    [TestMethod]
    public void Pass_ViewProjectionComposesViewThenProjection()
    {
        var pass = Fit(CasterMin, CasterMax);

        Assert.AreEqual(pass.View * pass.Projection, pass.ViewProjection);
    }

    [TestMethod]
    public void Shade_WithShadow_DimsOnlyTheDirectionalLight()
    {
        var lighting = new SceneLighting(-Vector3.UnitY, new Vector3(0.6f), new Vector3(0.4f), new Vector3(0.2f));

        Assert.AreEqual(new Vector3(0.4f), lighting.Shade(Vector3.UnitY, lit: 0), "Full shadow: ambient only.");
        Assert.AreEqual(lighting.Shade(Vector3.UnitY), lighting.Shade(Vector3.UnitY, lit: 1));
        AssertClose(new Vector3(0.7f), lighting.Shade(Vector3.UnitY, lit: 0.5f), 1e-6f);
        Assert.AreEqual(new Vector3(0.4f), lighting.Shade(Vector3.UnitY, lit: -1), "Clamped to [0, 1].");
        Assert.AreEqual(lighting.Shade(Vector3.UnitY), lighting.Shade(Vector3.UnitY, lit: 2));
    }

    private static ShadowPass Fit(Vector3 min, Vector3 max) => ShadowProjection.Fit(Sun, min, max, ShadowSettings.Default);

    private static IEnumerable<Vector3> Corners(Vector3 min, Vector3 max)
    {
        for (var i = 0; i < 8; i++)
        {
            yield return new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
        }
    }

    // How far a shift (in texels) is from a whole number of texels.
    private static float OffWholeTexels(float texels) => MathF.Abs(texels - MathF.Round(texels));

    private static Vector3 Ndc(Vector3 view, in Matrix4x4 projection)
    {
        var clip = Vector4.Transform(new Vector4(view, 1), projection);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance) =>
        Assert.IsLessThan(tolerance, Vector3.Distance(expected, actual), $"Expected {expected}, got {actual}.");
}
