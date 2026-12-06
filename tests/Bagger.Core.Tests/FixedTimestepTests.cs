using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class FixedTimestepTests
{
    [TestMethod]
    public void Defaults_To60StepsPerSecond()
    {
        var timestep = new FixedTimestep();

        Assert.AreEqual(1.0 / 60, timestep.StepSeconds, 1e-12);
        Assert.AreEqual(0.25, timestep.MaxFrameSeconds);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    public void Constructor_RejectsNonPositiveStep(double step)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new FixedTimestep(step));
    }

    [TestMethod]
    public void Constructor_RejectsMaxFrameShorterThanStep()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new FixedTimestep(0.1, 0.05));
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-0.5)]
    [DataRow(double.NaN)]
    public void Advance_IgnoresNonPositiveOrNaNElapsed(double elapsed)
    {
        var timestep = new FixedTimestep(0.1);

        Assert.AreEqual(0, timestep.Advance(elapsed));
        Assert.AreEqual(0, timestep.Alpha);
    }

    [TestMethod]
    public void Advance_AccumulatesPartialSteps()
    {
        var timestep = new FixedTimestep(0.1);

        Assert.AreEqual(0, timestep.Advance(0.06));
        Assert.AreEqual(0.6, timestep.Alpha, 1e-9);
        Assert.AreEqual(1, timestep.Advance(0.06));
        Assert.AreEqual(0.2, timestep.Alpha, 1e-9);
    }

    [TestMethod]
    public void Advance_RunsMultipleStepsForLongFrames()
    {
        var timestep = new FixedTimestep(0.1);

        Assert.AreEqual(2, timestep.Advance(0.25));
        Assert.AreEqual(0.5, timestep.Alpha, 1e-9);
    }

    [TestMethod]
    public void Advance_ClampsVeryLongFrames()
    {
        var timestep = new FixedTimestep(0.1, maxFrameSeconds: 0.3);

        Assert.AreEqual(3, timestep.Advance(10));
    }

    [TestMethod]
    public void Advance_ToleratesFloatingPointError()
    {
        var timestep = new FixedTimestep(0.1, maxFrameSeconds: 1);

        // 0.1 + 0.2 = 0.30000000000000004 and 0.3 / 0.1 = 2.9999999999999996 in IEEE 754.
        Assert.AreEqual(3, timestep.Advance(0.3));
        Assert.AreEqual(0, timestep.Alpha, 1e-6);
    }

    [TestMethod]
    public void GameTime_TotalSeconds_IsTickTimesStep()
    {
        var time = new GameTime(Tick: 30, StepSeconds: 0.5);

        Assert.AreEqual(15.0, time.TotalSeconds);
    }
}
