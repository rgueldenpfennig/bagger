using Bagger.Core.States;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GameStateMachineTests
{
    [TestMethod]
    public void NewMachine_StartsInBoot()
    {
        Assert.AreEqual(GameState.Boot, new GameStateMachine().Current);
    }

    [TestMethod]
    [DataRow(GameState.Boot, GameState.MainMenu)]
    [DataRow(GameState.MainMenu, GameState.Playing)]
    [DataRow(GameState.Playing, GameState.Paused)]
    [DataRow(GameState.Paused, GameState.Playing)]
    [DataRow(GameState.Paused, GameState.MainMenu)]
    public void IsAllowed_TableTransitions_AreAllowed(GameState from, GameState to)
    {
        Assert.IsTrue(GameStateMachine.IsAllowed(from, to));
    }

    [TestMethod]
    public void IsAllowed_EveryOtherPair_IsRejected()
    {
        var allowed = new HashSet<(GameState, GameState)>
        {
            (GameState.Boot, GameState.MainMenu),
            (GameState.MainMenu, GameState.Playing),
            (GameState.Playing, GameState.Paused),
            (GameState.Paused, GameState.Playing),
            (GameState.Paused, GameState.MainMenu),
        };

        foreach (var from in Enum.GetValues<GameState>())
        {
            foreach (var to in Enum.GetValues<GameState>())
            {
                Assert.AreEqual(allowed.Contains((from, to)), GameStateMachine.IsAllowed(from, to), $"{from} → {to}");
            }
        }
    }

    [TestMethod]
    public void TransitionTo_AllowedTransition_ChangesStateAndRaisesEvent()
    {
        var machine = new GameStateMachine();
        var transitions = new List<GameStateTransition>();
        machine.Transitioned += transitions.Add;

        machine.TransitionTo(GameState.MainMenu);
        machine.TransitionTo(GameState.Playing);

        Assert.AreEqual(GameState.Playing, machine.Current);
        CollectionAssert.AreEqual(
            new[] { new GameStateTransition(GameState.Boot, GameState.MainMenu), new GameStateTransition(GameState.MainMenu, GameState.Playing) },
            transitions);
    }

    [TestMethod]
    public void TransitionTo_InvalidTransition_ThrowsAndKeepsState()
    {
        var machine = new GameStateMachine();
        var raised = false;
        machine.Transitioned += _ => raised = true;

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => machine.TransitionTo(GameState.Playing));

        Assert.Contains("Boot", error.Message);
        Assert.AreEqual(GameState.Boot, machine.Current);
        Assert.IsFalse(raised);
    }

    [TestMethod]
    public void TryTransitionTo_InvalidTransition_ReturnsFalse()
    {
        var machine = new GameStateMachine();
        machine.TransitionTo(GameState.MainMenu);

        Assert.IsFalse(machine.TryTransitionTo(GameState.Paused));
        Assert.IsFalse(machine.CanTransitionTo(GameState.Paused));
        Assert.AreEqual(GameState.MainMenu, machine.Current);
    }

    [TestMethod]
    public void TryTransitionTo_WithoutSubscribers_Succeeds()
    {
        var machine = new GameStateMachine();

        Assert.IsTrue(machine.TryTransitionTo(GameState.MainMenu));
        Assert.AreEqual(GameState.MainMenu, machine.Current);
    }
}
