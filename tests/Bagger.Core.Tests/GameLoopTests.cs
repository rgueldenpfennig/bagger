using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameLoopTests
{
    private const double StepMs = 100;

    private static (GameLoop Loop, RecordingGame Game, FakeGraphicsDevice Graphics) CreateLoop()
    {
        var game = new RecordingGame();
        var graphics = new FakeGraphicsDevice();
        var loop = new GameLoop(game, graphics, new FixedTimestep(StepMs / 1000, maxFrameSeconds: 1));
        return (loop, game, graphics);
    }

    [TestMethod]
    public void Constructor_RejectsNulls()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new GameLoop(null!, new FakeGraphicsDevice()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new GameLoop(new RecordingGame(), null!));
    }

    [TestMethod]
    public void FirstFrame_RendersWithoutUpdating()
    {
        var (loop, game, _) = CreateLoop();

        loop.OnFrame(5_000);

        Assert.IsEmpty(game.Updates);
        Assert.HasCount(1, game.Renders);
        Assert.AreEqual(0, loop.Tick);
        Assert.AreEqual(1, loop.Frame);
    }

    [TestMethod]
    public void Frames_RunFixedStepsWithSequentialTicks()
    {
        var (loop, game, _) = CreateLoop();

        loop.OnFrame(0);
        loop.OnFrame(250);

        Assert.HasCount(2, game.Updates);
        Assert.AreEqual(0, game.Updates[0].Time.Tick);
        Assert.AreEqual(1, game.Updates[1].Time.Tick);
        Assert.AreEqual(0.1, game.Updates[1].Time.StepSeconds, 1e-12);
        Assert.AreEqual(0.5, game.Renders[^1], 1e-9);
        Assert.AreEqual(2, loop.Tick);
    }

    [TestMethod]
    public void DefaultTimestep_Is60Hz()
    {
        var game = new RecordingGame();
        var loop = new GameLoop(game, new FakeGraphicsDevice());

        // Ten 100 ms frames (each below the 250 ms clamp) = 1 simulated second.
        for (var t = 0; t <= 1000; t += 100)
        {
            loop.OnFrame(t);
        }

        Assert.AreEqual(60, loop.Tick);
    }

    [TestMethod]
    public void KeyEvents_AreDeliveredToNextStepAsActions()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);

        loop.OnKey("KeyT", isDown: true);
        loop.OnFrame(StepMs);
        loop.OnFrame(2 * StepMs);
        loop.OnKey("KeyT", isDown: false);
        loop.OnFrame(3 * StepMs);

        Assert.IsTrue(game.Updates[0].Input.WasPressed(ControlAction.ChangeTool));
        Assert.IsTrue(game.Updates[1].Input.IsHeld(ControlAction.ChangeTool));
        Assert.IsFalse(game.Updates[1].Input.WasPressed(ControlAction.ChangeTool));
        Assert.IsFalse(game.Updates[2].Input.IsHeld(ControlAction.ChangeTool));
    }

    [TestMethod]
    public void HeldKey_GivesAFullAxis()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);

        loop.OnKey("KeyW", isDown: true);
        loop.OnFrame(StepMs);

        Assert.AreEqual(1f, game.Updates[0].Input.Drive);
    }

    [TestMethod]
    public void SetActions_AreMergedWithTheKeyboard_LargerAbsoluteValueWins()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);
        loop.OnKey("KeyQ", isDown: true); // swing left: +1

        loop.SetActions(new ActionFrame(Drive: -0.4f, Turn: 0, Swing: -0.5f, Boom: 0.3f, Stick: 0, Tool: 0, ActionSet.Empty, ActionSet.Empty));
        loop.OnFrame(StepMs);

        var input = game.Updates[0].Input;
        Assert.AreEqual(1f, input.Swing, "The key's full deflection beats the half stick.");
        Assert.AreEqual(-0.4f, input.Drive);
        Assert.AreEqual(0.3f, input.Boom);
    }

    [TestMethod]
    public void SetActions_HeldAxesLastUntilChanged_PressedOnlyForOneStep()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);
        var pressed = ActionSet.Empty.With(ControlAction.CameraMode);

        loop.SetActions(new ActionFrame(0.5f, 0, 0, 0, 0, 0, pressed, pressed));
        loop.OnFrame(0.5 * StepMs); // no step in this frame: the press waits for the next one
        loop.SetActions(new ActionFrame(0.5f, 0, 0, 0, 0, 0, pressed, ActionSet.Empty));
        loop.OnFrame(2 * StepMs);

        Assert.HasCount(2, game.Updates);
        Assert.IsTrue(game.Updates[0].Input.WasPressed(ControlAction.CameraMode));
        Assert.IsFalse(game.Updates[1].Input.WasPressed(ControlAction.CameraMode));
        Assert.IsTrue(game.Updates[1].Input.IsHeld(ControlAction.CameraMode));
        Assert.AreEqual(0.5f, game.Updates[1].Input.Drive);
    }

    [TestMethod]
    public void ReleaseKeys_ReleasesHeldKeys()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);
        loop.OnKey("KeyW", isDown: true);

        loop.ReleaseKeys();
        loop.OnFrame(StepMs);

        Assert.IsTrue(game.Updates[0].Input.Held.IsEmpty);
    }

    [TestMethod]
    public void ReleaseKeys_AlsoReleasesOtherDevicesActions()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);
        var pressed = ActionSet.Empty.With(ControlAction.ChangeTool);
        loop.SetActions(new ActionFrame(1, 0, 0, 0, 0, 0, pressed, pressed));

        loop.ReleaseKeys();
        loop.OnFrame(StepMs);

        Assert.AreEqual(ActionFrame.None, game.Updates[0].Input);
    }

    [TestMethod]
    public void NotSimulating_RendersWithoutUpdating()
    {
        var (loop, game, _) = CreateLoop();
        loop.IsSimulating = false;

        loop.OnFrame(0);
        loop.OnFrame(5 * StepMs);

        Assert.IsEmpty(game.Updates);
        Assert.HasCount(2, game.Renders);
        Assert.AreEqual(0, loop.Tick);
        Assert.AreEqual(2, loop.Frame);
    }

    [TestMethod]
    public void ResumingSimulation_DoesNotCatchUpOnSkippedTime()
    {
        var (loop, game, _) = CreateLoop();
        loop.OnFrame(0);
        loop.IsSimulating = false;
        loop.OnFrame(5 * StepMs);

        loop.IsSimulating = true;
        loop.OnFrame(6 * StepMs);

        Assert.HasCount(1, game.Updates);
        Assert.AreEqual(1, loop.Tick);
    }

    [TestMethod]
    public void Snapshot_ReportsCountersSizeAndSortedKeys()
    {
        var (loop, _, graphics) = CreateLoop();
        graphics.Width = 1920;
        graphics.Height = 1080;
        loop.OnKey("KeyW", isDown: true);
        loop.OnKey("ArrowLeft", isDown: true);
        loop.OnFrame(0);
        loop.OnFrame(StepMs);

        var snapshot = loop.Snapshot();

        Assert.AreEqual(1, snapshot.Tick);
        Assert.AreEqual(2, snapshot.Frame);
        Assert.AreEqual(1920, snapshot.Width);
        Assert.AreEqual(1080, snapshot.Height);
        CollectionAssert.AreEqual(new[] { "ArrowLeft", "KeyW" }, snapshot.HeldKeys.ToArray());
    }

    [TestMethod]
    public void Snapshot_ReportsLastFrameRenderStats()
    {
        var (loop, _, graphics) = CreateLoop();
        graphics.LastFrameStats = new Graphics.RenderStats(DrawCalls: 2, Triangles: 8204);

        var snapshot = loop.Snapshot();

        Assert.AreEqual(2, snapshot.DrawCalls);
        Assert.AreEqual(8204, snapshot.Triangles);
    }
}
