using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ScreenStackTests
{
    private static Screen Menu(string id, params ScreenItem[] items) => new(id, id.ToUpperInvariant(), items);

    private static ButtonItem Button(string id, Action? onActivate = null, bool enabled = true) =>
        new(id, id, onActivate ?? (() => { }), enabled);

    [TestMethod]
    public void NewStack_IsEmpty()
    {
        var stack = new ScreenStack();

        Assert.AreEqual(0, stack.Count);
        Assert.IsNull(stack.Top);
        Assert.IsFalse(stack.IsModalOpen);
        Assert.IsNull(stack.CreateViewModel());
    }

    [TestMethod]
    public void Push_PutsScreenOnTop()
    {
        var stack = new ScreenStack();
        var first = Menu("first", Button("a"));
        var second = Menu("second", Button("b"));

        stack.Push(first);
        stack.Push(second);

        Assert.AreEqual(2, stack.Count);
        Assert.AreSame(second, stack.Top);
        CollectionAssert.AreEqual(new[] { first, second }, stack.Screens.ToArray());
    }

    [TestMethod]
    public void Push_RejectsNullAndScreensAlreadyOpen()
    {
        var stack = new ScreenStack();
        var screen = Menu("s", Button("a"));
        stack.Push(screen);

        Assert.ThrowsExactly<ArgumentNullException>(() => stack.Push(null!));
        Assert.ThrowsExactly<InvalidOperationException>(() => stack.Push(screen));
        Assert.ThrowsExactly<InvalidOperationException>(() => new ScreenStack().Push(screen));
    }

    [TestMethod]
    public void Pop_RemovesTopAndAllowsReopening()
    {
        var stack = new ScreenStack();
        var first = Menu("first", Button("a"));
        var second = Menu("second", Button("b"));
        stack.Push(first);
        stack.Push(second);

        var popped = stack.Pop();
        stack.Push(popped);

        Assert.AreSame(second, popped);
        Assert.AreSame(second, stack.Top);
        Assert.AreEqual(2, stack.Count);
    }

    [TestMethod]
    public void Pop_EmptyStack_Throws()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => new ScreenStack().Pop());
    }

    [TestMethod]
    public void Back_WithoutBackAction_ClosesTopScreen()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("first", Button("a")));
        stack.Push(Menu("second", Button("b")));

        Assert.IsTrue(stack.Handle(NavigationCommand.Back));

        Assert.AreEqual("first", stack.Top?.Id);
    }

    [TestMethod]
    public void Back_WithBackAction_RunsItInsteadOfClosing()
    {
        var stack = new ScreenStack();
        var backs = 0;
        stack.Push(new Screen("root", "Root", [Button("a")], onBack: () => backs++));

        Assert.IsTrue(stack.Handle(NavigationCommand.Back));

        Assert.AreEqual(1, backs);
        Assert.AreEqual(1, stack.Count);
    }

    [TestMethod]
    public void Commands_OnEmptyStack_DoNothing()
    {
        var stack = new ScreenStack();

        foreach (var command in Enum.GetValues<NavigationCommand>())
        {
            Assert.IsFalse(stack.Handle(command), command.ToString());
        }
    }

    [TestMethod]
    public void IsModalOpen_ConsidersEveryScreenOnTheStack()
    {
        var stack = new ScreenStack();
        stack.Push(new Screen("hud", "HUD", [], isModal: false));
        Assert.IsFalse(stack.IsModalOpen);

        stack.Push(Menu("pause", Button("resume")));
        stack.Push(new Screen("overlay", "Overlay", [], isModal: false));

        Assert.IsTrue(stack.IsModalOpen);
    }

    [TestMethod]
    public void NewScreen_FocusesFirstEnabledItem()
    {
        var screen = Menu("s", Button("a", enabled: false), Button("b"), Button("c"));

        Assert.AreEqual("b", screen.FocusedItem?.Id);
    }

    [TestMethod]
    public void Screen_WithoutEnabledItems_HasNoFocus()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a", enabled: false)));

        Assert.IsNull(stack.Top?.FocusedItem);
        Assert.IsFalse(stack.Handle(NavigationCommand.Down));
        Assert.IsFalse(stack.Handle(NavigationCommand.Confirm));
        Assert.IsFalse(stack.Handle(NavigationCommand.Left));
        Assert.IsNull(stack.CreateViewModel()?.FocusedItem);
    }

    [TestMethod]
    public void Down_MovesFocusAndWrapsAround()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), Button("b"), Button("c")));

        stack.Handle(NavigationCommand.Down);
        Assert.AreEqual("b", stack.Top?.FocusedItem?.Id);
        stack.Handle(NavigationCommand.Down);
        stack.Handle(NavigationCommand.Down);

        Assert.AreEqual("a", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void Up_FromFirstItem_WrapsToLast()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), Button("b"), Button("c")));

        Assert.IsTrue(stack.Handle(NavigationCommand.Up));

        Assert.AreEqual("c", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void Navigation_SkipsDisabledItems()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), Button("b", enabled: false), Button("c")));

        stack.Handle(NavigationCommand.Down);
        Assert.AreEqual("c", stack.Top?.FocusedItem?.Id);
        stack.Handle(NavigationCommand.Up);

        Assert.AreEqual("a", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void Navigation_WithSingleEnabledItem_KeepsFocusAndReportsNoChange()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), Button("b", enabled: false)));

        Assert.IsFalse(stack.Handle(NavigationCommand.Down));
        Assert.IsFalse(stack.Handle(NavigationCommand.Up));
        Assert.AreEqual("a", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void DisablingFocusedItem_MovesFocusToNextEnabledItem()
    {
        var b = Button("b");
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), b, Button("c")));
        stack.Handle(NavigationCommand.Down);

        b.Enabled = false;

        Assert.AreEqual("c", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void EnablingItemOnScreenWithoutFocus_FocusesIt()
    {
        var a = Button("a", enabled: false);
        var stack = new ScreenStack();
        stack.Push(Menu("s", a));

        a.Enabled = true;

        Assert.AreSame(a, stack.Top?.FocusedItem);
    }

    [TestMethod]
    public void Confirm_InvokesFocusedButtonOnly()
    {
        var activated = new List<string>();
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a", () => activated.Add("a")), Button("b", () => activated.Add("b"))));
        stack.Handle(NavigationCommand.Down);

        Assert.IsTrue(stack.Handle(NavigationCommand.Confirm));

        CollectionAssert.AreEqual(new[] { "b" }, activated);
    }

    [TestMethod]
    public void LeftRight_OnButton_DoNothing()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a")));

        Assert.IsFalse(stack.Handle(NavigationCommand.Left));
        Assert.IsFalse(stack.Handle(NavigationCommand.Right));
    }

    [TestMethod]
    public void Activate_FocusesAndInvokesTheClickedItem()
    {
        var activated = new List<string>();
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a", () => activated.Add("a")), Button("b", () => activated.Add("b"))));

        Assert.IsTrue(stack.Activate("s", "b"));

        CollectionAssert.AreEqual(new[] { "b" }, activated);
        Assert.AreEqual("b", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void Activate_IgnoresStaleUnknownAndDisabledTargets()
    {
        var activated = 0;
        var stack = new ScreenStack();
        stack.Push(Menu("below", Button("a", () => activated++)));
        stack.Push(Menu("top", Button("a", () => activated++), Button("off", () => activated++, enabled: false)));

        Assert.IsFalse(stack.Activate("below", "a"));
        Assert.IsFalse(stack.Activate("top", "missing"));
        Assert.IsFalse(stack.Activate("top", "off"));
        Assert.IsFalse(new ScreenStack().Activate("top", "a"));

        Assert.AreEqual(0, activated);
    }

    [TestMethod]
    public void OptionGroup_LeftRightStepAndStopAtTheEnds()
    {
        var changes = new List<int>();
        var stack = new ScreenStack();
        stack.Push(Menu("s", new OptionGroupItem("units", "Units", ["Metric", "Imperial"], onChanged: changes.Add)));

        Assert.IsFalse(stack.Handle(NavigationCommand.Left));
        Assert.IsTrue(stack.Handle(NavigationCommand.Right));
        Assert.IsFalse(stack.Handle(NavigationCommand.Right));
        Assert.IsTrue(stack.Handle(NavigationCommand.Left));

        CollectionAssert.AreEqual(new[] { 1, 0 }, changes);
    }

    [TestMethod]
    public void OptionGroup_ConfirmCyclesToNextOption()
    {
        var group = new OptionGroupItem("q", "Quality", ["Low", "High"]);
        var stack = new ScreenStack();
        stack.Push(Menu("s", group));

        stack.Handle(NavigationCommand.Confirm);
        Assert.AreEqual(1, group.Selected);
        stack.Handle(NavigationCommand.Confirm);

        Assert.AreEqual(0, group.Selected);
    }

    [TestMethod]
    public void OptionGroup_ActivateWithOption_SelectsIt()
    {
        var group = new OptionGroupItem("q", "Quality", ["Low", "Mid", "High"]);
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), group));

        Assert.IsTrue(stack.Activate("s", "q", 2));

        Assert.AreEqual(2, group.Selected);
        Assert.AreSame(group, stack.Top?.FocusedItem);
        Assert.IsFalse(stack.Activate("s", "q", 2), "Selecting the selected option changes nothing.");
        Assert.IsFalse(stack.Activate("s", "q", 3), "Out-of-range options are ignored.");
    }

    [TestMethod]
    public void Focus_ByIdAcceptsOnlyEnabledItems()
    {
        var screen = Menu("s", Button("a"), Button("b"), Button("off", enabled: false));

        Assert.IsTrue(screen.Focus("b"));
        Assert.IsFalse(screen.Focus("off"));
        Assert.IsFalse(screen.Focus("missing"));
        Assert.AreEqual("b", screen.FocusedItem?.Id);
    }

    [TestMethod]
    public void Screen_RejectsInvalidArguments()
    {
        Assert.Throws<ArgumentException>(() => new Screen(" ", "T", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => new Screen("s", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => new Screen("s", "T", null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new Screen("s", "T", [null!]));
        Assert.Throws<ArgumentException>(() => new Screen("s", "T", [Button("a"), Button("a")]));
    }

    [TestMethod]
    public void CreateViewModel_DescribesTopScreen()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("below", Button("x")));
        stack.Push(new Screen(
            "settings",
            "Settings",
            [Button("back"), new OptionGroupItem("units", "Units", ["Metric", "Imperial"], selected: 1, enabled: false)]));

        var model = stack.CreateViewModel();

        Assert.IsNotNull(model);
        Assert.AreEqual("settings", model.Id);
        Assert.AreEqual("Settings", model.Title);
        Assert.IsTrue(model.Modal);
        Assert.AreEqual("back", model.FocusedItem);
        Assert.HasCount(2, model.Items);
        Assert.AreEqual("back", model.Items[0].Id);
        Assert.AreEqual(ScreenItemKind.Button, model.Items[0].Kind);
        Assert.AreEqual("back", model.Items[0].Label);
        Assert.IsTrue(model.Items[0].Enabled);
        Assert.IsEmpty(model.Items[0].Options);
        Assert.AreEqual(-1, model.Items[0].Selected);
        Assert.AreEqual(ScreenItemKind.OptionGroup, model.Items[1].Kind);
        Assert.IsFalse(model.Items[1].Enabled);
        CollectionAssert.AreEqual(new[] { "Metric", "Imperial" }, model.Items[1].Options.ToArray());
        Assert.AreEqual(1, model.Items[1].Selected);
    }

    [TestMethod]
    public void Version_ChangesOnlyWhenSomethingVisibleChanges()
    {
        var stack = new ScreenStack();
        var v0 = stack.Version;
        stack.Push(Menu("s", Button("a"), Button("b")));
        var v1 = stack.Version;

        stack.Handle(NavigationCommand.Left);
        var v2 = stack.Version;
        stack.Handle(NavigationCommand.Down);

        Assert.IsGreaterThan(v0, v1);
        Assert.AreEqual(v1, v2);
        Assert.IsGreaterThan(v2, stack.Version);
    }

    [TestMethod]
    public void PoppedScreen_NoLongerChangesStackVersion()
    {
        var b = Button("b");
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), b));
        stack.Pop();
        var version = stack.Version;

        b.Enabled = false;

        Assert.AreEqual(version, stack.Version);
    }

    [TestMethod]
    public void ReplaceAll_SwapsEveryScreenAndKeepsFocusById()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("first", Button("a"), Button("b")));
        stack.Push(Menu("second", Button("c"), Button("d")));
        stack.Handle(NavigationCommand.Down);
        var oldScreens = stack.Screens.ToArray();
        var version = stack.Version;

        stack.ReplaceAll(old => new Screen(old.Id, "new " + old.Id, [Button("x"), Button("d"), Button("a")]));

        Assert.IsGreaterThan(version, stack.Version);
        CollectionAssert.AreEqual(new[] { "new first", "new second" }, stack.Screens.Select(s => s.Title).ToArray());
        Assert.AreEqual("a", stack.Screens[0].FocusedItem?.Id);
        Assert.AreEqual("d", stack.Screens[1].FocusedItem?.Id);
        stack.Push(oldScreens[0]); // detached, so it can be opened again
        Assert.AreSame(oldScreens[0], stack.Top);
    }

    [TestMethod]
    public void ReplaceAll_WhenFocusedItemIsGone_FocusesFirstEnabledItem()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a"), Button("b")));
        stack.Handle(NavigationCommand.Down);

        stack.ReplaceAll(_ => Menu("s", Button("x", enabled: false), Button("y")));

        Assert.AreEqual("y", stack.Top?.FocusedItem?.Id);
    }

    [TestMethod]
    public void ReplaceAll_ReturningTheSameScreen_KeepsIt()
    {
        var stack = new ScreenStack();
        var screen = Menu("s", Button("a"));
        stack.Push(screen);

        stack.ReplaceAll(old => old);

        Assert.AreSame(screen, stack.Top);
        var version = stack.Version;
        screen.Items[0].Enabled = false;
        Assert.IsGreaterThan(version, stack.Version, "The kept screen still reports changes.");
    }

    [TestMethod]
    public void ReplaceAll_WiresNewScreensAndUnwiresOldOnes()
    {
        var stack = new ScreenStack();
        var old = Menu("s", Button("a"), Button("b"));
        stack.Push(old);
        var replacement = Menu("s", Button("a"), Button("b"));
        stack.ReplaceAll(_ => replacement);
        var version = stack.Version;

        old.Items[1].Enabled = false;
        Assert.AreEqual(version, stack.Version);

        replacement.Items[1].Enabled = false;
        Assert.IsGreaterThan(version, stack.Version);
    }

    [TestMethod]
    public void ReplaceAll_RejectsInvalidReplacements()
    {
        var stack = new ScreenStack();
        stack.Push(Menu("s", Button("a")));
        var elsewhere = Menu("other", Button("b"));
        new ScreenStack().Push(elsewhere);

        Assert.ThrowsExactly<ArgumentNullException>(() => stack.ReplaceAll(null!));
        Assert.ThrowsExactly<InvalidOperationException>(() => stack.ReplaceAll(_ => null!));
        Assert.ThrowsExactly<InvalidOperationException>(() => stack.ReplaceAll(_ => elsewhere));
    }

    [TestMethod]
    public void Handle_RaisesFeedbackOnlyWhenTheCommandDidSomething()
    {
        var stack = new ScreenStack();
        var feedback = new List<ScreenFeedback>();
        stack.Feedback += feedback.Add;
        stack.Handle(NavigationCommand.Down); // no screen
        stack.Push(Menu("s", new OptionGroupItem("o", "O", ["x", "y"], 0, _ => { }), Button("b")));

        stack.Handle(NavigationCommand.Right);
        stack.Handle(NavigationCommand.Down);
        stack.Handle(NavigationCommand.Left); // a button has no options
        stack.Handle(NavigationCommand.Confirm);
        stack.Handle(NavigationCommand.Back); // closes the screen

        CollectionAssert.AreEqual(
            new[] { ScreenFeedback.OptionChanged, ScreenFeedback.FocusMoved, ScreenFeedback.Confirmed, ScreenFeedback.Back },
            feedback);
    }

    [TestMethod]
    public void FocusItem_FocusesTheHoveredItemAndRaisesFocusMovedOnlyWhenItMoved()
    {
        var stack = new ScreenStack();
        var feedback = new List<ScreenFeedback>();
        stack.Feedback += feedback.Add;
        Assert.IsFalse(stack.FocusItem("s", "b")); // no screen
        stack.Push(Menu("s", Button("a"), Button("b"), Button("off", enabled: false)));

        Assert.IsTrue(stack.FocusItem("s", "b"));
        Assert.IsFalse(stack.FocusItem("s", "b")); // already focused
        Assert.IsFalse(stack.FocusItem("other", "a"));
        Assert.IsFalse(stack.FocusItem("s", "off"));
        Assert.IsFalse(stack.FocusItem("s", "missing"));

        Assert.AreEqual("b", stack.Top!.FocusedItem!.Id);
        CollectionAssert.AreEqual(new[] { ScreenFeedback.FocusMoved }, feedback);
    }

    [TestMethod]
    public void Activate_RaisesConfirmedOnlyWhenAnItemWasActivated()
    {
        var stack = new ScreenStack();
        var feedback = new List<ScreenFeedback>();
        stack.Feedback += feedback.Add;
        stack.Push(Menu("s", Button("a"), Button("off", enabled: false)));

        stack.Activate("other", "a");
        stack.Activate("s", "off");
        stack.Activate("s", "missing");
        stack.Activate("s", "a");

        CollectionAssert.AreEqual(new[] { ScreenFeedback.Confirmed }, feedback);
    }
}
