using Bagger.Core.Diagnostics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class FrameRateCounterTests
{
    [TestMethod]
    public void Constructor_RejectsNonPositiveWindow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRateCounter(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRateCounter(-1));
    }

    [TestMethod]
    public void NewCounter_ReportsZero()
    {
        Assert.AreEqual(0, new FrameRateCounter().FramesPerSecond);
    }

    [TestMethod]
    public void FullWindow_ReportsAverageFrameRate()
    {
        var counter = new FrameRateCounter(windowMs: 500);
        var updates = 0;

        // 60 Hz: one frame every 16.67 ms; 30 intervals = 500 ms.
        for (var i = 0; i <= 30; i++)
        {
            updates += counter.AddFrame(i * 1000.0 / 60) ? 1 : 0;
        }

        Assert.AreEqual(1, updates);
        Assert.AreEqual(60, counter.FramesPerSecond, 1e-6);
    }

    [TestMethod]
    public void IncompleteWindow_KeepsPreviousValue()
    {
        var counter = new FrameRateCounter(windowMs: 100);
        counter.AddFrame(0);
        counter.AddFrame(50);
        Assert.IsTrue(counter.AddFrame(100));

        Assert.IsFalse(counter.AddFrame(150));

        Assert.AreEqual(20, counter.FramesPerSecond, 1e-9);
    }

    [TestMethod]
    public void ClockGoingBackwards_StartsNewWindow()
    {
        var counter = new FrameRateCounter(windowMs: 100);
        counter.AddFrame(1000);

        Assert.IsFalse(counter.AddFrame(10));
        Assert.IsFalse(counter.AddFrame(60));
        Assert.IsTrue(counter.AddFrame(110));

        Assert.AreEqual(20, counter.FramesPerSecond, 1e-9);
    }
}
