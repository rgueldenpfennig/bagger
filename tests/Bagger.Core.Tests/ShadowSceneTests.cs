using System.Numerics;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

/// <summary>How <see cref="GameScene"/> renders the sun's shadow map.</summary>
[TestClass]
public sealed class ShadowSceneTests
{
    /// <summary>
    /// The documented draw-call bound: the shadow pass draws every caster again, so a frame may cost at most twice
    /// the draw calls of the frame without shadows, plus this many.
    /// </summary>
    private const int ShadowDrawCallAllowance = 4;

    private const int SoilChunks = 8 * 8;

    [TestMethod]
    public void Render_DrawsOneShadowPassWithExactlyTheExcavatorsInstances()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        var (pass, meshes, models) = graphics.ShadowPasses.Single();
        var (drawn, drawnModels) = graphics.Draws.Single();
        CollectionAssert.AreEquivalent(drawn[SoilChunks..], meshes, "The excavator casts; the soil does not.");
        CollectionAssert.AreEquivalent(drawnModels[SoilChunks..], models);
        Assert.AreEqual(pass, scene.LastShadowPass);
    }

    [TestMethod]
    public void Render_ShadowPassUsesTheDefaultSettingsAndTheSun()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        var pass = graphics.ShadowPasses.Single().Pass;
        Assert.AreEqual(ShadowSettings.Default, scene.Shadows);
        Assert.AreEqual(1024, pass.Resolution);
        Assert.AreEqual(ShadowProjection.LightView(scene.Lighting.LightDirection), pass.View);
    }

    [TestMethod]
    public void Render_FitsTheShadowMapAroundEveryCasterVertexButNotTheWholeGround()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();

        scene.Render(graphics, alpha: 0);

        var (pass, meshes, models) = graphics.ShadowPasses.Single();
        for (var i = 0; i < meshes.Length; i++)
        {
            var mesh = graphics.Meshes[meshes[i]];
            for (var v = 0; v < mesh.VertexCount; v++)
            {
                var texel = pass.ToShadowMap(Vector3.Transform(mesh.GetPosition(v), models[i]));
                Assert.IsTrue(texel.X is > 0 and < 1 && texel.Y is > 0 and < 1 && texel.Z is > 0 and < 1, $"Vertex {v} of caster {i}: {texel}");
            }
        }

        Assert.IsLessThan(GameScene.GroundSize / 4f, pass.Size, "The map covers the machine, not the 64 m of soil.");
    }

    [TestMethod]
    public void Render_DrawCallsAtMostDoubleThoseWithoutShadowsPlusASmallConstant()
    {
        var unshadowed = new FakeGraphicsDevice();
        new GameScene { Shadows = default }.Render(unshadowed, alpha: 0);
        var shadowed = new FakeGraphicsDevice();
        new GameScene().Render(shadowed, alpha: 0);

        var before = unshadowed.LastFrameStats.DrawCalls;
        var after = shadowed.LastFrameStats.DrawCalls;
        Assert.IsGreaterThan(before, after, "The shadow pass adds draw calls.");
        Assert.IsLessThanOrEqualTo((2 * before) + ShadowDrawCallAllowance, after);
        Assert.AreEqual(102, before, "The frame budget in src/Bagger.Core/Graphics/README.md.");
        Assert.AreEqual(140, after);
    }

    [TestMethod]
    public void Render_WithShadowsOff_DrawsNoShadowPass()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene { Shadows = new ShadowSettings(enabled: false, 1024, 0, 0) };

        scene.Render(graphics, alpha: 0);

        Assert.IsEmpty(graphics.ShadowPasses);
        Assert.IsNull(scene.LastShadowPass);
        CollectionAssert.DoesNotContain(graphics.Calls, "DrawShadowCasters");
    }

    [TestMethod]
    public void Render_UsesTheLightAndShadowSettingsSetFromCore()
    {
        var graphics = new FakeGraphicsDevice();
        var sun = new Vector3(0.3f, -1f, -0.2f);
        var scene = new GameScene
        {
            Lighting = new SceneLighting(sun, new Vector3(0.6f), new Vector3(0.3f), new Vector3(0.1f)),
            Shadows = new ShadowSettings(enabled: true, resolution: 2048, depthBias: 0.02f, normalOffset: 1f),
        };

        scene.Render(graphics, alpha: 0);

        var pass = graphics.ShadowPasses.Single().Pass;
        Assert.AreEqual(2048, pass.Resolution);
        Assert.AreEqual(ShadowProjection.LightView(sun), pass.View);
        Assert.AreEqual(0.02f / pass.DepthRange, pass.DepthBias, 1e-7f);
        Assert.AreEqual(scene.Lighting, graphics.Frames.Single().Lighting);
    }

    [TestMethod]
    public void Render_ShadowPassIsDeterministic()
    {
        var a = new FakeGraphicsDevice();
        var b = new FakeGraphicsDevice();

        new GameScene().Render(a, alpha: 0);
        new GameScene().Render(b, alpha: 0.7);

        Assert.AreEqual(a.ShadowPasses.Single().Pass, b.ShadowPasses.Single().Pass);
    }

    [TestMethod]
    public void Render_ShadowFollowsTheMachineAsItDrives()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);
        var spawn = graphics.ShadowPasses[^1].Pass;

        Run(scene, ControlInput.None with { Drive = 1 }, steps: 120);
        scene.Render(graphics, alpha: 0);

        var driven = graphics.ShadowPasses[^1].Pass;
        Assert.IsGreaterThan(1f, scene.Excavator.Pose.Position.X, "It drove forward.");
        Assert.AreEqual(spawn.Size, driven.Size, "Driving straight keeps the texel size.");
        AssertCentered(driven, scene);
        Assert.AreNotEqual(spawn.Projection, driven.Projection);
    }

    [TestMethod]
    public void Render_ShadowFollowsTheArmAsItSlewsAndArticulates()
    {
        var graphics = new FakeGraphicsDevice();
        var scene = new GameScene();
        scene.Render(graphics, alpha: 0);
        var before = graphics.ShadowPasses[^1];

        scene.Excavator.SetJoint(JointKind.Swing, MathF.PI / 2);
        scene.Excavator.SetJoint(JointKind.Boom, 0.9f);
        scene.Render(graphics, alpha: 0);

        var after = graphics.ShadowPasses[^1];
        AssertCentered(after.Pass, scene);
        Assert.AreNotEqual(before.Pass.Projection, after.Pass.Projection, "The map moved with the arm.");
        CollectionAssert.AreNotEqual(before.Models, after.Models, "The casters are drawn where they are now.");
    }

    [TestMethod]
    public void Snapshot_ReportsTheCameraAndTheLastShadowMap()
    {
        var scene = new GameScene();
        var shell = new GameShell(scene, new FakeGraphicsDevice(), scene: scene);
        shell.Start();
        Assert.IsNull(shell.Snapshot().Shadow, "Nothing rendered yet.");

        shell.OnFrame(0);
        var snapshot = shell.Snapshot();

        Assert.AreEqual(scene.Camera, snapshot.Camera?.ToCamera());
        Assert.AreEqual(new ShadowSnapshot(1024, scene.LastShadowPass!.Value.Size), snapshot.Shadow);
    }

    [TestMethod]
    public void CameraSnapshot_RejectsNull() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => CameraSnapshot.From(null!));

    // The excavator's bounds lie inside the map: its center maps near the middle.
    private static void AssertCentered(ShadowPass pass, GameScene scene)
    {
        var batch = new InstanceBatch();
        var renderer = new ExcavatorRenderer();
        renderer.AddInstances(new FakeGraphicsDevice(), batch, scene.Excavator);
        var center = pass.ToShadowMap((renderer.Bounds.Min + renderer.Bounds.Max) / 2);
        Assert.AreEqual(0.5f, center.X, 0.1f);
        Assert.AreEqual(0.5f, center.Y, 0.1f);
    }

    private static void Run(GameScene scene, in ControlInput controls, int steps)
    {
        var time = new GameTime(0, 1.0 / FixedTimestep.DefaultStepsPerSecond);
        for (var i = 0; i < steps; i++)
        {
            scene.Update(time with { Tick = i }, controls);
        }
    }
}
