using Bagger.Core.Input;
using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GamepadNavigationTests
{
    private readonly GamepadNavigation _navigation = new();
    private GamepadState _previous = GamepadState.Idle;

    private List<NavigationCommand> Frame(GamepadState state, double timestampMs, bool active = true)
    {
        var commands = new List<NavigationCommand>();
        _navigation.Update(_previous, state, timestampMs, active, commands);
        _previous = state;
        return commands;
    }

    [TestMethod]
    [DataRow(GamepadButton.DPadUp, NavigationCommand.Up)]
    [DataRow(GamepadButton.DPadDown, NavigationCommand.Down)]
    [DataRow(GamepadButton.DPadLeft, NavigationCommand.Left)]
    [DataRow(GamepadButton.DPadRight, NavigationCommand.Right)]
    public void DPad_MovesAtOnce(GamepadButton button, NavigationCommand expected)
    {
        CollectionAssert.AreEqual(new[] { expected }, Frame(GamepadState.WithButtons(button), 0));
    }

    [TestMethod]
    [DataRow(0f, -1f, NavigationCommand.Up)]
    [DataRow(0f, 1f, NavigationCommand.Down)]
    [DataRow(-1f, 0f, NavigationCommand.Left)]
    [DataRow(1f, 0f, NavigationCommand.Right)]
    [DataRow(0.5f, -0.8f, NavigationCommand.Up)]
    [DataRow(0.8f, 0.5f, NavigationCommand.Right)]
    public void LeftStick_MovesInItsMainDirection(float x, float y, NavigationCommand expected)
    {
        CollectionAssert.AreEqual(new[] { expected }, Frame(GamepadState.Create(leftStick: new(x, y)), 0));
    }

    [TestMethod]
    public void LeftStick_BelowTheThreshold_DoesNotMove()
    {
        Assert.IsEmpty(Frame(GamepadState.Create(leftStick: new(0, -0.4f)), 0));
    }

    [TestMethod]
    public void DPad_WinsOverTheStick()
    {
        var state = GamepadState.Create(leftStick: new(0, 1), rightStick: default, (GamepadButton.DPadUp, 1f));

        CollectionAssert.AreEqual(new[] { NavigationCommand.Up }, Frame(state, 0));
    }

    [TestMethod]
    public void HeldDirection_RepeatsAfterTheDelayThenAtTheInterval()
    {
        var down = GamepadState.WithButtons(GamepadButton.DPadDown);
        var count = 0;
        var delay = GamepadNavigation.RepeatDelayMs;
        var interval = GamepadNavigation.RepeatIntervalMs;

        count += Frame(down, 0).Count;
        count += Frame(down, delay - 1).Count;
        Assert.AreEqual(1, count, "Nothing repeats before the delay.");

        count += Frame(down, delay).Count;
        Assert.AreEqual(2, count, "First repeat after the delay.");

        count += Frame(down, delay + interval - 1).Count;
        count += Frame(down, delay + interval).Count;
        count += Frame(down, delay + (2 * interval)).Count;
        Assert.AreEqual(4, count, "Then one repeat per interval.");
    }

    [TestMethod]
    public void HeldDirection_AfterALongFrame_RepeatsOnceAndDoesNotCatchUp()
    {
        var down = GamepadState.WithButtons(GamepadButton.DPadDown);
        Frame(down, 0);

        Assert.HasCount(1, Frame(down, 5_000));
        Assert.IsEmpty(Frame(down, 5_001));
        Assert.HasCount(1, Frame(down, 5_000 + GamepadNavigation.RepeatIntervalMs));
    }

    [TestMethod]
    public void ChangingDirection_MovesAtOnce()
    {
        Frame(GamepadState.WithButtons(GamepadButton.DPadDown), 0);

        CollectionAssert.AreEqual(new[] { NavigationCommand.Up }, Frame(GamepadState.WithButtons(GamepadButton.DPadUp), 10));
        Assert.IsEmpty(Frame(GamepadState.Idle, 20));
        CollectionAssert.AreEqual(new[] { NavigationCommand.Up }, Frame(GamepadState.WithButtons(GamepadButton.DPadUp), 30));
    }

    [TestMethod]
    public void A_ConfirmsAndB_GoesBack_OncePerPress()
    {
        CollectionAssert.AreEqual(new[] { NavigationCommand.Confirm }, Frame(GamepadState.WithButtons(GamepadButton.A), 0));
        Assert.IsEmpty(Frame(GamepadState.WithButtons(GamepadButton.A), 1_000), "Holding A does not repeat.");
        Frame(GamepadState.Idle, 1_010);
        CollectionAssert.AreEqual(new[] { NavigationCommand.Back }, Frame(GamepadState.WithButtons(GamepadButton.B), 1_020));
        Assert.IsEmpty(Frame(GamepadState.WithButtons(GamepadButton.B), 2_000));
    }

    [TestMethod]
    public void Inactive_GivesNothing_AndWhatWasHeldWaitsForARelease()
    {
        var held = GamepadState.Create(leftStick: new(0, 1), rightStick: default, (GamepadButton.A, 1f));
        Assert.IsEmpty(Frame(held, 0, active: false));

        Assert.IsEmpty(Frame(held, 10), "Held when the screen opened: no move, no confirm.");
        Assert.IsEmpty(Frame(held, 2_000), "No repeat either.");

        Frame(GamepadState.Idle, 2_010);
        CollectionAssert.AreEqual(new[] { NavigationCommand.Down, NavigationCommand.Confirm }, Frame(held, 2_020));
    }

    [TestMethod]
    public void Update_RejectsNulls()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _navigation.Update(null!, GamepadState.Idle, 0, true, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => _navigation.Update(GamepadState.Idle, null!, 0, true, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => _navigation.Update(GamepadState.Idle, GamepadState.Idle, 0, true, null!));
    }
}
