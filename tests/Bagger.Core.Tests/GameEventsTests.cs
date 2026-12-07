using Bagger.Core.Simulation;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameEventsTests
{
    private readonly record struct Ping(int Value) : IGameEvent;

    private readonly record struct Pong(int Value) : IGameEvent;

    [TestMethod]
    public void Deliver_HandsEventsToSubscribersInPublishOrder_AcrossTypes()
    {
        var events = new GameEvents();
        var log = new List<string>();
        events.Subscribe((in Ping e) => log.Add($"ping {e.Value}"));
        events.Subscribe((in Pong e) => log.Add($"pong {e.Value}"));

        events.Publish(new Ping(1));
        events.Publish(new Pong(2));
        events.Publish(new Ping(3));
        events.Publish(new Pong(4));
        Assert.IsEmpty(log, "Nothing is delivered before the end of the tick.");
        Assert.AreEqual(4, events.PendingCount);
        events.Deliver();

        CollectionAssert.AreEqual(new[] { "ping 1", "pong 2", "ping 3", "pong 4" }, log);
        Assert.AreEqual(0, events.PendingCount);
    }

    [TestMethod]
    public void Deliver_CallsEverySubscriberOfAType_InSubscriptionOrder()
    {
        var events = new GameEvents();
        var log = new List<string>();
        events.Subscribe((in Ping e) => log.Add("first"));
        events.Subscribe((in Ping e) => log.Add("second"));

        events.Publish(new Ping(1));
        events.Deliver();

        CollectionAssert.AreEqual(new[] { "first", "second" }, log);
    }

    [TestMethod]
    public void EventsPublishedWhileDelivering_WaitForTheNextDelivery()
    {
        var events = new GameEvents();
        var log = new List<int>();
        events.Subscribe((in Ping e) =>
        {
            log.Add(e.Value);
            if (e.Value < 3)
            {
                events.Publish(new Ping(e.Value + 1));
            }
        });

        events.Publish(new Ping(1));
        events.Deliver();
        CollectionAssert.AreEqual(new[] { 1 }, log);
        Assert.AreEqual(1, events.PendingCount);

        events.Deliver();
        events.Deliver();
        events.Deliver();

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, log);
        Assert.AreEqual(0, events.PendingCount);
    }

    [TestMethod]
    public void Unsubscribe_StopsDelivery()
    {
        var events = new GameEvents();
        var count = 0;
        void Count(in Ping e) => count++;
        events.Subscribe<Ping>(Count);

        Assert.IsTrue(events.Unsubscribe<Ping>(Count));
        Assert.IsFalse(events.Unsubscribe<Ping>(Count));
        events.Publish(new Ping(1));
        events.Deliver();

        Assert.AreEqual(0, count);
        Assert.HasCount(1, events.GetRecent(), "Events without subscribers are still recorded.");
    }

    [TestMethod]
    public void Subscribe_RejectsNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new GameEvents().Subscribe<Ping>(null!));
    }

    [TestMethod]
    public void GetRecent_IsBounded_AndKeepsTheNewestEventsOldestFirst()
    {
        var events = new GameEvents();
        Assert.AreEqual(GameEvents.DefaultRecentCapacity, events.RecentCapacity);
        for (var i = 0; i < 100; i++)
        {
            events.Tick = i;
            events.Publish(new Ping(i));
            events.Deliver();
        }

        var recent = events.GetRecent();

        Assert.HasCount(GameEvents.DefaultRecentCapacity, recent);
        CollectionAssert.AreEqual(
            Enumerable.Range(100 - GameEvents.DefaultRecentCapacity, GameEvents.DefaultRecentCapacity).Select(tick => new EventRecord(tick, nameof(Ping))).ToArray(),
            recent);
    }

    [TestMethod]
    public void GetRecent_BeforeTheBufferIsFull_ReturnsEveryEvent()
    {
        var events = new GameEvents(recentCapacity: 3);
        events.Publish(new Ping(1));
        events.Publish(new Pong(2));
        events.Deliver();

        CollectionAssert.AreEqual(new[] { new EventRecord(0, nameof(Ping)), new EventRecord(0, nameof(Pong)) }, events.GetRecent());
    }

    [TestMethod]
    public void Constructor_RejectsANonPositiveCapacity()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GameEvents(0));
    }

    [TestMethod]
    public void PublishAndDeliver_DoNotAllocate_OnceTheBuffersHaveGrown()
    {
        var events = new GameEvents();
        var sum = 0;
        events.Subscribe((in Ping e) => sum += e.Value);
        events.Subscribe((in Pong e) => sum -= e.Value);
        void RunTick()
        {
            for (var i = 0; i < 50; i++)
            {
                events.Publish(new Ping(i));
                events.Publish(new Pong(i));
            }

            events.Deliver();
        }

        RunTick();
        RunTick();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 0; tick < 100; tick++)
        {
            RunTick();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(0L, allocated);
        Assert.AreEqual(0, sum);
    }
}
