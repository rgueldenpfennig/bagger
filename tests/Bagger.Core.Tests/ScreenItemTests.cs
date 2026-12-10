using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ScreenItemTests
{
    [TestMethod]
    public void Button_RejectsInvalidArguments()
    {
        Assert.Throws<ArgumentException>(() => new ButtonItem("", "Label", () => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ButtonItem("id", null!, () => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new ButtonItem("id", "Label", null!));
    }

    [TestMethod]
    public void OptionGroup_RejectsInvalidArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new OptionGroupItem("id", "Label", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OptionGroupItem("id", "Label", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OptionGroupItem("id", "Label", ["a"], selected: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OptionGroupItem("id", "Label", ["a"], selected: 1));
    }

    [TestMethod]
    public void OptionGroup_Select_ReportsChangesOnce()
    {
        var changes = new List<int>();
        var group = new OptionGroupItem("units", "Units", ["Metric", "Imperial"], onChanged: changes.Add);

        Assert.IsTrue(group.Select(1));
        Assert.IsFalse(group.Select(1));

        Assert.AreEqual(1, group.Selected);
        CollectionAssert.AreEqual(new[] { 1 }, changes);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.Select(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.Select(-1));
    }

    [TestMethod]
    public void Kinds_MatchItemTypes()
    {
        Assert.AreEqual(ScreenItemKind.Button, new ButtonItem("b", "B", () => { }).Kind);
        Assert.AreEqual(ScreenItemKind.OptionGroup, new OptionGroupItem("o", "O", ["x"]).Kind);
        Assert.AreEqual(ScreenItemKind.Slider, new SliderItem("s", "S", ["x"]).Kind);
    }

    [TestMethod]
    public void Slider_RejectsInvalidArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new SliderItem("id", "Label", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SliderItem("id", "Label", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SliderItem("id", "Label", ["a"], selected: 1));
    }

    [TestMethod]
    public void Slider_LeftAndRight_StepAndStopAtTheEnds()
    {
        var changes = new List<int>();
        var slider = new SliderItem("volume", "Volume", ["0", "50", "100"], selected: 1, onChanged: changes.Add);
        var stack = new ScreenStack();
        stack.Push(new Screen("s", "S", [slider]));

        stack.Handle(NavigationCommand.Right);
        var atTop = stack.Handle(NavigationCommand.Right);
        stack.Handle(NavigationCommand.Left);
        stack.Handle(NavigationCommand.Left);
        var atBottom = stack.Handle(NavigationCommand.Left);

        Assert.IsFalse(atTop, "Right at the top changes nothing.");
        Assert.IsFalse(atBottom, "Left at the bottom changes nothing.");
        CollectionAssert.AreEqual(new[] { 2, 1, 0 }, changes);
    }

    [TestMethod]
    public void Slider_Confirm_DoesNotWrap()
    {
        var slider = new SliderItem("volume", "Volume", ["0", "50", "100"], selected: 2);
        var stack = new ScreenStack();
        stack.Push(new Screen("s", "S", [slider]));

        var handled = stack.Handle(NavigationCommand.Confirm);

        Assert.IsFalse(handled);
        Assert.AreEqual(2, slider.Selected);
    }

    [TestMethod]
    public void Slider_ActivatedWithAStep_PicksIt()
    {
        var slider = new SliderItem("volume", "Volume", ["0", "50", "100"], selected: 2);
        var stack = new ScreenStack();
        stack.Push(new Screen("s", "S", [slider]));

        var picked = stack.Activate("s", "volume", 1);
        var outOfRange = stack.Activate("s", "volume", 3);

        Assert.IsTrue(picked);
        Assert.IsFalse(outOfRange);
        Assert.AreEqual(1, slider.Selected);
        var model = stack.CreateViewModel()!.Items[0];
        Assert.AreEqual((ScreenItemKind.Slider, 1), (model.Kind, model.Selected));
        CollectionAssert.AreEqual(new[] { "0", "50", "100" }, model.Options.ToArray());
    }

    [TestMethod]
    public void Enabled_SettingSameValue_DoesNotNotify()
    {
        var button = new ButtonItem("b", "B", () => { });
        var stack = new ScreenStack();
        stack.Push(new Screen("s", "S", [button]));
        var version = stack.Version;

        button.Enabled = true;

        Assert.AreEqual(version, stack.Version);
    }

    [TestMethod]
    public void TextItem_IsReadOnly()
    {
        var item = new TextItem("error", "Something went wrong.");
        var screen = new Screen("s", "S", [item, new ButtonItem("ok", "OK", () => { })]);

        Assert.AreEqual(ScreenItemKind.Text, item.Kind);
        Assert.IsFalse(item.Enabled);
        Assert.AreEqual("Something went wrong.", item.Label);
        Assert.AreEqual("ok", screen.FocusedItem?.Id, "Text is never focused.");
        Assert.IsFalse(screen.Focus("error"));
        Assert.IsFalse(item.Activate(-1));
    }

    [TestMethod]
    public void NoteItem_IsReadOnly()
    {
        var item = new NoteItem("version", "Version 0.1.0");
        var screen = new Screen("s", "S", [new ButtonItem("ok", "OK", () => { }), item]);

        Assert.AreEqual(ScreenItemKind.Note, item.Kind);
        Assert.IsFalse(item.Enabled);
        Assert.AreEqual("Version 0.1.0", item.Label);
        Assert.IsFalse(screen.Focus("version"), "A note is never focused.");
        Assert.IsFalse(item.Activate(-1));
    }
}
