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
