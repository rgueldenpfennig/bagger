using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.E2E;

/// <summary>
/// The excavator's shape detail (#26) in the real app: chamfered blocks whose bevels show as their own luminance band,
/// and what the hoses and the rest of the detail cost per frame.
/// </summary>
[TestClass]
public sealed class ShapeDetailTests : BrowserTest
{
    private const int Tolerance = 3;

    // Luminance (0–255) that separates two bands clearly: far more than anti-aliasing noise on a flat face.
    private const double BandStep = 15;

    // The frame before #26 (src/Bagger.Core/Graphics/README.md, "Frame budget"): 64 soil chunks of 2,048 triangles and
    // the tracked excavator with its bucket, 14 instances and 2,772 triangles, drawn in the main and the shadow pass.
    private const int SoilChunks = 64;
    private const int SoilTriangles = SoilChunks * 2048;
    private const int ExcavatorInstancesBefore = 14;
    private const int ExcavatorTrianglesBefore = 2772;

    // The detail adds one instance per hose piece (two hoses per cylinder, three pieces each) and, loosely, at most this
    // many triangles per pass (1,252 today: see GameSceneTests.ShapeDetailTriangles).
    private const int HosePieces = 4 * 2 * 3;
    private const int DetailTriangleBound = 2000;

    [TestMethod]
    public async Task Chamfers_CounterweightShowsALitBevelBandBetweenItsTopAndBack()
    {
        await OpenGameAsync();
        var state = await SettledStateAsync();
        var reference = ShadowReference.From(state);
        var house = reference.Excavator.Transforms[ComponentKind.UpperStructure];
        var parts = BuiltInParts.House;
        var top = parts.DeckHeight + parts.EngineHoodHeight + 0.05f;
        var back = -parts.TailRadius;
        const float Chamfer = ExcavatorMeshes.CounterweightChamfer;

        // From the chase camera (behind and above), the counterweight's top, its top-rear bevel and its back face lie
        // one above the other on screen. Probe the middle of each facet at three places across the machine, between the
        // bolt heads.
        var faces = new (string Name, Vector3 Normal, Func<float, Vector3> At)[]
        {
            ("top", Vector3.UnitY, z => new Vector3(back + Chamfer + 0.1f, top, z)),
            ("bevel", Vector3.Normalize(new Vector3(-1, 1, 0)), z => new Vector3(back + (Chamfer / 2), top - (Chamfer / 2), z)),
            ("back", -Vector3.UnitX, z => new Vector3(back, top - Chamfer - 0.2f, z)),
        };
        var probes = new List<(string Name, Vector3 World, int[] Expected)>();
        foreach (var z in (float[])[-0.4f, 0, 0.4f])
        {
            foreach (var (name, normal, at) in faces)
            {
                var world = Vector3.Transform(at(z), house);
                Assert.IsTrue(reference.IsVisible(world), $"The {name} facet at z = {z} is in view.");
                var lit = !reference.IsShadowed(world + (Vector3.TransformNormal(normal, house) * 0.01f));
                probes.Add(($"{name} at z = {z}", world, reference.Shaded(ExcavatorPalette.Body, Vector3.TransformNormal(normal, house), lit)));
            }
        }

        var pixels = await ReadPixelsAsync([.. probes.Select(p => reference.ToScreen(p.World))]);
        await AssertUnchangedAsync(state);

        for (var i = 0; i < probes.Count; i++)
        {
            AssertColor(probes[i].Expected, pixels[i], Tolerance, $"Counterweight {probes[i].Name} at {reference.ToPixel(probes[i].World)}");
        }

        for (var i = 0; i < probes.Count; i += faces.Length)
        {
            var (topBand, bevelBand, backBand) = (ShadowReference.Luminance(pixels[i]), ShadowReference.Luminance(pixels[i + 1]), ShadowReference.Luminance(pixels[i + 2]));
            Assert.IsGreaterThan(bevelBand + BandStep, topBand, $"{probes[i].Name}: the sunlit top is brighter than the bevel.");
            Assert.IsGreaterThan(backBand + BandStep, bevelBand, $"{probes[i + 1].Name}: the bevel still catches the sun, the back face does not.");
        }

        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Detail_AddsOneDrawCallPerHosePieceAndFewTriangles()
    {
        await OpenGameAsync();

        var state = await WaitForStateAsync(s => s.Frame > 2 && s.DrawCalls > 0);

        // Both passes draw the excavator: the main pass and the shadow pass.
        Assert.AreEqual(SoilChunks + (2 * (ExcavatorInstancesBefore + HosePieces)), state.DrawCalls, state.ToString());
        Assert.IsGreaterThan(SoilTriangles + (2 * ExcavatorTrianglesBefore), state.Triangles, "The detail adds triangles.");
        Assert.IsLessThanOrEqualTo(SoilTriangles + (2 * (ExcavatorTrianglesBefore + DetailTriangleBound)), state.Triangles, "… but only a few.");
    }
}
