using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class UiPresenterTests
{
    [TestMethod]
    public void Constructor_RejectsNull()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new UiPresenter(null!));
    }

    [TestMethod]
    public void EmptyStack_NeedsNoUpdate()
    {
        var presenter = new UiPresenter(new ScreenStack());

        Assert.IsFalse(presenter.TryTakeUpdate(out var json));
        Assert.IsNull(json);
    }

    [TestMethod]
    public void OpeningAScreen_PushesItsModelOnce()
    {
        var stack = new ScreenStack();
        var presenter = new UiPresenter(stack);
        stack.Push(new Screen("menu", "Menu", [new ButtonItem("go", "Go", () => { })]));

        Assert.IsTrue(presenter.TryTakeUpdate(out var json));
        Assert.AreEqual("menu", ScreenJson.Deserialize(json)?.Id);
        Assert.IsFalse(presenter.TryTakeUpdate(out _), "Unchanged model must not be pushed again.");
    }

    [TestMethod]
    public void FocusChange_PushesNewModel()
    {
        var stack = new ScreenStack();
        var presenter = new UiPresenter(stack);
        stack.Push(new Screen("menu", "Menu", [new ButtonItem("a", "A", () => { }), new ButtonItem("b", "B", () => { })]));
        presenter.TryTakeUpdate(out _);

        stack.Handle(NavigationCommand.Down);

        Assert.IsTrue(presenter.TryTakeUpdate(out var json));
        Assert.AreEqual("b", ScreenJson.Deserialize(json)?.FocusedItem);
    }

    [TestMethod]
    public void ChangeBelowTheTopScreen_DoesNotPush()
    {
        var hidden = new ButtonItem("x", "X", () => { });
        var stack = new ScreenStack();
        var presenter = new UiPresenter(stack);
        stack.Push(new Screen("below", "Below", [hidden, new ButtonItem("y", "Y", () => { })]));
        stack.Push(new Screen("top", "Top", [new ButtonItem("a", "A", () => { })]));
        presenter.TryTakeUpdate(out _);

        hidden.Enabled = false;

        Assert.IsFalse(presenter.TryTakeUpdate(out _));
    }

    [TestMethod]
    public void ClosingTheLastScreen_PushesNull()
    {
        var stack = new ScreenStack();
        var presenter = new UiPresenter(stack);
        stack.Push(new Screen("menu", "Menu", []));
        presenter.TryTakeUpdate(out _);

        stack.Pop();

        Assert.IsTrue(presenter.TryTakeUpdate(out var json));
        Assert.AreEqual("null", json);
    }

    [TestMethod]
    public void OpenAndCloseBetweenUpdates_PushesNothing()
    {
        var stack = new ScreenStack();
        var presenter = new UiPresenter(stack);

        stack.Push(new Screen("menu", "Menu", []));
        stack.Pop();

        Assert.IsFalse(presenter.TryTakeUpdate(out _));
    }
}
