using Bagger.Core.Simulation;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class WorldTests
{
    private sealed class RecordingSystem(SystemPhase phase, string name, List<string> log) : IGameSystem
    {
        public SystemPhase Phase => phase;

        public void Update(World world, GameTime time) => log.Add(name);
    }

    private sealed class PublishingSystem(Action<World> publish) : IGameSystem
    {
        public SystemPhase Phase => SystemPhase.Machine;

        public void Update(World world, GameTime time) => publish(world);
    }

    private readonly record struct Ping(int Value) : IGameEvent;

    private static GameTime Time(long tick) => new(tick, 1.0 / 60);

    [TestMethod]
    public void Update_RunsSystemsInPhaseOrder_WhateverOrderTheyWereAddedIn()
    {
        var log = new List<string>();
        var world = new World();
        world.AddSystem(new RecordingSystem(SystemPhase.Presentation, "presentation", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Rules, "rules", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Input, "input", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Objects, "objects", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Machine, "machine", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Soil, "soil", log));

        world.Update(Time(0));

        CollectionAssert.AreEqual(new[] { "input", "machine", "soil", "objects", "rules", "presentation" }, log);
    }

    [TestMethod]
    public void Update_RunsSystemsOfOnePhaseInTheOrderTheyWereAdded()
    {
        var log = new List<string>();
        var world = new World();
        world.AddSystem(new RecordingSystem(SystemPhase.Machine, "machine 1", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Input, "input", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Machine, "machine 2", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Presentation, "presentation", log));
        world.AddSystem(new RecordingSystem(SystemPhase.Machine, "machine 3", log));

        world.Update(Time(0));
        world.Update(Time(1));

        string[] tick = ["input", "machine 1", "machine 2", "machine 3", "presentation"];
        CollectionAssert.AreEqual(tick.Concat(tick).ToArray(), log);
        Assert.HasCount(5, world.Systems);
    }

    [TestMethod]
    public void AddSystem_RejectsNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new World().AddSystem(null!));
    }

    [TestMethod]
    public void Spawn_AssignsAscendingIdsThatAreNeverReused()
    {
        var world = new World();
        var a = world.Spawn("a");
        var b = world.Spawn("b");
        Assert.IsTrue(world.Despawn(b));

        var c = world.Spawn("c");

        Assert.AreEqual(new EntityId(1), a);
        Assert.AreEqual(new EntityId(2), b);
        Assert.AreEqual(new EntityId(3), c);
        Assert.AreNotEqual(EntityId.None, a);
        Assert.AreEqual("#3", c.ToString());
    }

    [TestMethod]
    public void Entities_IterateInIdOrder_AfterDespawns()
    {
        var world = new World();
        var ids = Enumerable.Range(0, 10).Select(i => world.Spawn($"entity {i}")).ToArray();
        world.Despawn(ids[0]);
        world.Despawn(ids[4]);
        world.Despawn(ids[9]);
        var late = world.Spawn("late");

        var order = world.Entities.Select(entity => entity.Id.Value).ToArray();

        CollectionAssert.AreEqual(new[] { 2, 3, 4, 6, 7, 8, 9, late.Value }, order);
        Assert.AreEqual("entity 5", world.Entities[3].Value);
    }

    [TestMethod]
    public void Get_FindsEveryEntityById_AndKeepsIdsStable()
    {
        var world = new World();
        var ids = Enumerable.Range(0, 20).Select(i => world.Spawn($"entity {i}")).ToArray();
        world.Despawn(ids[7]);

        for (var i = 0; i < ids.Length; i++)
        {
            Assert.AreEqual(i != 7, world.Contains(ids[i]));
            if (i != 7)
            {
                Assert.AreEqual($"entity {i}", world.Get<string>(ids[i]));
            }
        }
    }

    [TestMethod]
    public void Get_ThrowsForAMissingEntityOrTheWrongType()
    {
        var world = new World();
        var id = world.Spawn("text");

        Assert.ThrowsExactly<KeyNotFoundException>(() => world.Get<string>(new EntityId(99)));
        Assert.ThrowsExactly<KeyNotFoundException>(() => world.Get<List<int>>(id));
        Assert.IsFalse(world.Despawn(new EntityId(99)));
        Assert.ThrowsExactly<ArgumentNullException>(() => world.Spawn(null!));
    }

    [TestMethod]
    public void Update_DeliversTheTicksEventsAfterEverySystemRan()
    {
        var log = new List<string>();
        var world = new World();
        world.AddSystem(new PublishingSystem(w => w.Events.Publish(new Ping(1))));
        world.AddSystem(new RecordingSystem(SystemPhase.Presentation, "presentation", log));
        world.Events.Subscribe((in Ping ping) => log.Add($"ping {ping.Value}"));

        world.Update(Time(5));

        CollectionAssert.AreEqual(new[] { "presentation", "ping 1" }, log);
        Assert.AreEqual(new EventRecord(5, nameof(Ping)), world.Events.GetRecent().Single());
    }

    [TestMethod]
    public void EventsPublishedBetweenTicks_AreStampedWithTheNextTick()
    {
        var world = new World();
        world.Update(Time(7));

        world.Events.Publish(new Ping(2));
        Assert.AreEqual(8, world.Tick);
        world.DeliverEvents();

        Assert.AreEqual(new EventRecord(8, nameof(Ping)), world.Events.GetRecent().Single());
    }
}
