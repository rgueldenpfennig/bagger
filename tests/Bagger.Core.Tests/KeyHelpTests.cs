using Bagger.Core.Hud;
using Bagger.Core.Input;
using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class KeyHelpTests
{
    private static readonly Translations English = Translations.For("en");
    private static readonly Translations German = Translations.For("de");

    private static KeyHelpRowModel Row(KeyHelpModel help, string id) => help.Groups.SelectMany(group => group.Rows).Single(row => row.Id == id);

    private static string Keys(KeyHelpRowModel row) => string.Join(", ", row.Keys.Select(alternative => string.Join(" / ", alternative)));

    [TestMethod]
    [DataRow("KeyW", "W")]
    [DataRow("KeyZ", "Z")]
    [DataRow("Digit7", "7")]
    [DataRow("ArrowUp", "↑")]
    [DataRow("ArrowDown", "↓")]
    [DataRow("ArrowLeft", "←")]
    [DataRow("ArrowRight", "→")]
    [DataRow("Backquote", "`")]
    [DataRow("Escape", "Esc")]
    [DataRow("Space", "Space")]
    [DataRow("ShiftRight", "Shift")]
    [DataRow("F3", "F3")]
    [DataRow("Numpad4", "Numpad4")]
    [DataRow("Keyboard", "Keyboard")]
    [DataRow("Digits", "Digits")]
    public void KeyLabels_English_AreFriendly(string code, string expected)
    {
        Assert.AreEqual(expected, KeyLabels.For(code, English));
    }

    [TestMethod]
    [DataRow("Space", "Leertaste")]
    [DataRow("ControlLeft", "Strg")]
    [DataRow("Delete", "Entf")]
    [DataRow("KeyW", "W")]
    public void KeyLabels_German_TranslateNamedKeys(string code, string expected)
    {
        Assert.AreEqual(expected, KeyLabels.For(code, German));
    }

    [TestMethod]
    public void KeyLabels_RejectMissingArguments()
    {
        Assert.ThrowsExactly<ArgumentException>(() => KeyLabels.For(string.Empty, English));
        Assert.ThrowsExactly<ArgumentNullException>(() => KeyLabels.For("KeyW", null!));
    }

    [TestMethod]
    public void Layout_ListsEveryActionExactlyOnce()
    {
        var listed = KeyHelp.Layout.SelectMany(group => group.Rows).SelectMany(row => row.Actions).ToArray();

        CollectionAssert.AreEquivalent(Enum.GetValues<ControlAction>(), listed);
    }

    [TestMethod]
    public void Layout_HasTheFourGroupsAndUniqueIds()
    {
        CollectionAssert.AreEqual(new[] { "driving", "house-arm", "tool", "view" }, KeyHelp.Layout.Select(group => group.Id).ToArray());
        var rowIds = KeyHelp.Layout.SelectMany(group => group.Rows).Select(row => row.Id).ToArray();
        Assert.HasCount(rowIds.Length, rowIds.Distinct());
    }

    [TestMethod]
    public void Create_DefaultKeysInEnglish()
    {
        var help = KeyHelp.Create(new KeyboardBindings(KeyMap.Default), English);

        Assert.AreEqual("Controls", help.Title);
        CollectionAssert.AreEqual(new[] { "Driving", "House & arm", "Tool", "View" }, help.Groups.Select(group => group.Title).ToArray());
        Assert.AreEqual("Forward / backward", Row(help, "drive").Label);
        Assert.AreEqual("W / S", Keys(Row(help, "drive")));
        Assert.AreEqual("A / D", Keys(Row(help, "turn")));
        Assert.AreEqual("I / K, ↑ / ↓", Keys(Row(help, "boom")));
        Assert.AreEqual("J / L, ← / →", Keys(Row(help, "stick")));
        Assert.AreEqual("U / O", Keys(Row(help, "tool")));
        Assert.AreEqual("H", Keys(Row(help, "key-help")));
        Assert.AreEqual("Esc, P", Keys(Row(help, "pause")));
    }

    [TestMethod]
    public void Create_InGerman_TranslatesGroupsActionsAndKeys()
    {
        var keyMap = new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>> { [ControlAction.ChangeTool] = ["Space"] });

        var help = KeyHelp.Create(new KeyboardBindings(keyMap), German);

        Assert.AreEqual("Steuerung", help.Title);
        CollectionAssert.AreEqual(new[] { "Fahren", "Oberwagen & Arm", "Anbaugerät", "Ansicht" }, help.Groups.Select(group => group.Title).ToArray());
        Assert.AreEqual("Vor / zurück", Row(help, "drive").Label);
        Assert.AreEqual("Gerät wechseln", Row(help, "change-tool").Label);
        Assert.AreEqual("Leertaste", Keys(Row(help, "change-tool")));
    }

    [TestMethod]
    public void Create_CustomMap_ShowsRemappedAndUnboundKeys()
    {
        var keyMap = new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.DriveForward] = ["ArrowUp", "KeyZ"],
            [ControlAction.DriveBackward] = ["ArrowDown"],
            [ControlAction.KeyHelp] = ["F1"],
        });

        var help = KeyHelp.Create(new KeyboardBindings(keyMap), English);

        Assert.AreEqual("↑ / ↓, Z / –", Keys(Row(help, "drive")));
        Assert.AreEqual("F1", Keys(Row(help, "key-help")));
        Assert.AreEqual(KeyHelp.Unbound, Keys(Row(help, "pause")), "Unbound actions are still listed.");
        Assert.HasCount(KeyHelp.Layout.SelectMany(group => group.Rows).Count(), help.Groups.SelectMany(group => group.Rows));
    }

    [TestMethod]
    public void Create_RejectsMissingArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => KeyHelp.Create(null!, English));
        Assert.ThrowsExactly<ArgumentNullException>(() => KeyHelp.Create(new KeyboardBindings(KeyMap.Default), null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new KeyboardBindings(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new KeyboardBindings(KeyMap.Default).LabelsFor(ControlAction.Pause, null!));
    }

    [TestMethod]
    public void KeyboardBindings_AreTheKeyboard()
    {
        var bindings = new KeyboardBindings(KeyMap.Default);

        Assert.AreEqual(InputDevice.Keyboard, bindings.Device);
        Assert.AreSame(KeyMap.Default, bindings.KeyMap);
        CollectionAssert.AreEqual(new[] { "Esc", "P" }, bindings.LabelsFor(ControlAction.Pause, English).ToArray());
    }
}
