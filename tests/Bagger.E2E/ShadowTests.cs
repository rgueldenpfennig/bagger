using System.Numerics;

namespace Bagger.E2E;

/// <summary>
/// The sun's shadow map in the real app: canvas pixels compared with the shadow <see cref="ShadowReference"/>
/// ray-casts on the CPU for the same excavator, sun and camera.
/// </summary>
[TestClass]
public sealed class ShadowTests : BrowserTest
{
    private const int Tolerance = 3;

    // Ground points this far from the shadow's edge (and from the excavator on screen) count as clearly inside or
    // outside: several pixels, more than the soft PCF edge (about 2 cm) and the normal offset.
    private const float EdgeMargin = 0.12f;

    // Draw calls of a frame without shadows (src/Bagger.Core/Graphics/README.md, "Frame budget") and the documented
    // allowance: the shadow pass may at most double them, plus this constant.
    private const int UnshadowedDrawCalls = 78;
    private const int ShadowDrawCallAllowance = 4;

    [TestMethod]
    public async Task Shadow_DarkensTheGroundInsideTheMachinesSilhouetteOnly()
    {
        await OpenGameAsync();
        var state = await SettledStateAsync();
        var reference = ShadowReference.From(state);

        var (shadowed, lit) = reference.ClassifyGround(halfSize: 10, spacing: 0.25f, EdgeMargin);

        Assert.IsGreaterThanOrEqualTo(20, shadowed.Count, "The shadow is large enough to see from the chase camera.");
        await AssertGroundAsync(state, reference, ShadowReference.Spread(shadowed, 40), ShadowReference.Spread(lit, 40));
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Shadow_FollowsTheHouseAndArmAfterASlew()
    {
        await OpenGameAsync();
        var spawn = ShadowReference.From(await SettledStateAsync());

        await Page.Keyboard.DownAsync("KeyQ");
        await WaitForStateAsync(s => s.Excavator!.Joints.Swing > 0.8f);
        await Page.Keyboard.UpAsync("KeyQ");
        var state = await SettledStateAsync();
        var reference = ShadowReference.From(state);

        // Ground the arm now shades that lay in the sun before the slew, and the other way round.
        var (shadowed, lit) = reference.ClassifyGround(halfSize: 10, spacing: 0.25f, EdgeMargin);
        var newlyShadowed = shadowed.Where(p => !spawn.IsShadowed(p)).ToList();
        var newlyLit = lit.Where(spawn.IsShadowed).ToList();
        Assert.IsGreaterThan(0.5f, state.Excavator!.Joints.Swing);
        Assert.IsGreaterThanOrEqualTo(5, newlyShadowed.Count, "The slew moved the shadow onto other ground.");
        await AssertGroundAsync(state, reference, ShadowReference.Spread(newlyShadowed, 30), ShadowReference.Spread(newlyLit, 30));
        await AssertGroundAsync(state, reference, ShadowReference.Spread(shadowed, 30), ShadowReference.Spread(lit, 30));
    }

    [TestMethod]
    public async Task Shadow_LitGroundInsideTheShadowMapShowsNoAcne()
    {
        await OpenGameAsync();
        var state = await SettledStateAsync();
        var reference = ShadowReference.From(state);

        // Lit ground well inside the shadow map's area, where acne (stripes of false shadow) would show.
        var (_, lit) = reference.ClassifyGround(halfSize: 6, spacing: 0.25f, radius: 0.3f);
        var patches = lit
            .Where(p => reference.Pass.ToShadowMap(p) is { X: > 0.1f and < 0.9f, Y: > 0.1f and < 0.9f })
            .ToList();
        Assert.IsGreaterThanOrEqualTo(3, patches.Count, "Lit ground near the machine is in view.");

        var litLuminance = ShadowReference.Luminance(reference.LitGrass);
        foreach (var patch in ShadowReference.Spread(patches, 5))
        {
            var (x, y) = reference.ToPixel(patch);
            var block = await ReadBlockAsync(x - 4, y - 4, 9);
            var luminances = block.Select(ShadowReference.Luminance).ToList();
            var spread = luminances.Max() - luminances.Min();
            Assert.IsLessThanOrEqualTo(2.0, spread, $"Luminance spread of the 9 × 9 patch at {patch} (pixel {x}, {y}).");
            Assert.AreEqual(litLuminance, luminances.Average(), Tolerance, $"The patch at {patch} is in full sun.");
        }

        await AssertUnchangedAsync(state);
    }

    [TestMethod]
    public async Task Shadow_LitTopOfTheEngineHoodShowsNoSelfShadowAcne()
    {
        await OpenGameAsync();
        var state = await SettledStateAsync();

        // The engine hood's top faces the sun and also casts into the shadow map (the excavator shades itself): the
        // flat face acne would stripe. Same spot as RenderingTests' body probe: about (−1.2, 2.2, −0.6), behind the cab.
        var x = (int)(0.5101 * state.Width);
        var y = (int)(0.5644 * state.Height);
        var block = await ReadBlockAsync(x - 4, y - 4, 9);

        var luminances = block.Select(ShadowReference.Luminance).ToList();
        Assert.IsLessThanOrEqualTo(2.0, luminances.Max() - luminances.Min(), "Luminance spread of the 9 × 9 patch on the hood.");
    }

    [TestMethod]
    public async Task Shadow_BeginsWhereTheTrackTouchesTheGround()
    {
        await OpenGameAsync();
        var state = await SettledStateAsync();
        Assert.AreEqual(new PointState(0, 0, 0), state.Excavator!.Position, "At the spawn point, facing +X.");
        Assert.AreEqual(0f, state.Excavator.Heading);
        var reference = ShadowReference.From(state);

        // Behind the left (cab side) track: the first ground the camera sees past the track's rear end, then the next
        // 30 cm, which the track shades. Of the lines along the track (2.5 m gauge, 0.6 m shoes), take the one where
        // the shadow comes from the lowest caster surface, so that the least bias would already detach it.
        var behind = Enumerable.Range(0, 13)
            .Select(i => StripBehindTrack(reference, -1.55f + (i * 0.05f)))
            .Where(strip => strip.All(reference.IsShadowed))
            .MinBy(strip => strip.Max(reference.CasterGap));
        Assert.IsNotNull(behind, "Geometrically, the ground behind the track lies in its shadow.");
        var gap = behind.Max(reference.CasterGap);
        Assert.IsLessThan(0.6f, gap, "Only the track shades this ground, so a bias of a few decimeters would light it.");
        var pixels = behind.Select(reference.ToPixel).Distinct().ToList();
        Assert.IsGreaterThanOrEqualTo(8, pixels.Count, "The strip spans several pixels.");

        // Peter-panning (too much bias) would detach the shadow from the track and leave a sunlit strip next to it.
        var colors = await ReadPixelsAsync([.. pixels.Select(p => ((p.X + 0.5) / state.Width, (p.Y + 0.5) / state.Height))]);
        await AssertUnchangedAsync(state);
        var threshold = (ShadowReference.Luminance(reference.LitGrass) + ShadowReference.Luminance(reference.ShadowedGrass)) / 2;
        for (var i = 0; i < colors.Length; i++)
        {
            Assert.IsLessThan(
                threshold,
                ShadowReference.Luminance(colors[i]),
                $"Pixel {pixels[i]} ({i} pixels from the contact, caster {gap:0.00} m above) is sunlit: [{string.Join(", ", colors[i])}].");
        }
    }

    [TestMethod]
    public async Task Shadow_PassAtMostDoublesTheDrawCallsAndCoversOnlyTheMachine()
    {
        await OpenGameAsync();

        var state = await WaitForStateAsync(s => s.Frame > 2 && s.Shadow is not null);

        Assert.IsGreaterThan(UnshadowedDrawCalls, state.DrawCalls, "The shadow pass draws the casters again.");
        Assert.IsLessThanOrEqualTo((2 * UnshadowedDrawCalls) + ShadowDrawCallAllowance, state.DrawCalls);
        Assert.AreEqual(1024, state.Shadow!.Resolution);
        Assert.IsLessThan(16f, state.Shadow.Size, "Fitted around the machine, not the 64 m of soil.");
    }

    // Ground points from where the camera first sees the ground behind the track's rear end, 1 cm apart, 30 cm long.
    private static List<Vector3> StripBehindTrack(ShadowReference reference, float z)
    {
        var contact = 0f;
        while (!reference.IsVisible(new Vector3(contact, 0, z)))
        {
            contact -= 0.005f;
            Assert.IsGreaterThan(-5f, contact, "The ground behind the track is in view.");
        }

        return [.. Enumerable.Range(0, 31).Select(i => new Vector3(contact - (i * 0.01f), 0, z))];
    }

    // Asserts that the shadowed points show soil in shadow (ambient light only) and the lit points soil in full sun.
    private async Task AssertGroundAsync(EngineState state, ShadowReference reference, List<Vector3> shadowed, List<Vector3> lit)
    {
        var pixels = await ReadPixelsAsync([.. shadowed.Concat(lit).Select(reference.ToScreen)]);
        await AssertUnchangedAsync(state);
        for (var i = 0; i < pixels.Length; i++)
        {
            var inShadow = i < shadowed.Count;
            var point = inShadow ? shadowed[i] : lit[i - shadowed.Count];
            AssertColor(
                inShadow ? reference.ShadowedGrass : reference.LitGrass,
                pixels[i],
                Tolerance,
                $"Ground at {point} {(inShadow ? "in" : "outside")} the shadow");
        }
    }

    // The state once the excavator and the camera have stopped moving (the camera eases toward its target): unchanged
    // over 10 simulation steps. Steps are counted, not wall time, because a busy browser can skip frames.
    private async Task<EngineState> SettledStateAsync()
    {
        var previous = await WaitForStateAsync(s => s.Frame > 2 && s.Camera is not null);
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var state = await WaitForStateAsync(s => s.Tick >= previous.Tick + 10, timeoutMs: 20_000);
            if (IsSameScene(previous, state))
            {
                return state;
            }

            previous = state;
        }

        throw new TimeoutException($"The scene did not settle. Last state: {previous}");
    }

    // Fails if the scene moved after the reference was taken, so a mismatch is not blamed on the shadow.
    private async Task AssertUnchangedAsync(EngineState settled)
    {
        var now = await GetStateAsync();
        Assert.IsTrue(IsSameScene(settled, now), $"The scene moved while the pixels were read: {settled} → {now}");
    }

    private static bool IsSameScene(EngineState a, EngineState b) =>
        Distance(a.Camera!.Position, b.Camera!.Position) < 1e-3
        && Distance(a.Camera.Target, b.Camera.Target) < 1e-3
        && a.Excavator! == b.Excavator!;

    // Reads a square of canvas pixels (top-left corner and size in pixels, rows from the top) inside the next frame.
    private async Task<int[][]> ReadBlockAsync(int left, int top, int size) =>
        await Page.EvaluateAsync<int[][]>("""
            ([left, top, size]) => new Promise(resolve => requestAnimationFrame(() => {
              const gl = document.querySelector('[data-testid=game-canvas]').getContext('webgl2');
              const px = new Uint8Array(size * size * 4);
              gl.readPixels(left, gl.drawingBufferHeight - top - size, size, size, gl.RGBA, gl.UNSIGNED_BYTE, px);
              const result = [];
              for (let i = 0; i < size * size; i++) {
                result.push(Array.from(px.subarray(i * 4, i * 4 + 4)));
              }
              resolve(result);
            }))
            """, new[] { left, top, size });

    private static double Distance(PointState a, PointState b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));
}
