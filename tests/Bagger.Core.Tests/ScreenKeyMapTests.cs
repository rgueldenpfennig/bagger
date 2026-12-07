using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ScreenKeyMapTests
{
    [TestMethod]
    [DataRow("ArrowUp", false, NavigationCommand.Up)]
    [DataRow("ArrowDown", false, NavigationCommand.Down)]
    [DataRow("ArrowLeft", false, NavigationCommand.Left)]
    [DataRow("ArrowRight", false, NavigationCommand.Right)]
    [DataRow("Tab", false, NavigationCommand.Down)]
    [DataRow("Tab", true, NavigationCommand.Up)]
    [DataRow("Enter", false, NavigationCommand.Confirm)]
    [DataRow("NumpadEnter", false, NavigationCommand.Confirm)]
    [DataRow("Space", false, NavigationCommand.Confirm)]
    [DataRow("Escape", false, NavigationCommand.Back)]
    public void TryMap_ScreenKeys_MapToCommands(string code, bool shift, NavigationCommand expected)
    {
        Assert.IsTrue(ScreenKeyMap.TryMap(code, shift, out var command));
        Assert.AreEqual(expected, command);
    }

    [TestMethod]
    [DataRow("KeyW")]
    [DataRow("KeyP")]
    [DataRow("ShiftLeft")]
    public void TryMap_OtherKeys_AreNotMapped(string code)
    {
        Assert.IsFalse(ScreenKeyMap.TryMap(code, shift: false, out _));
    }

    [TestMethod]
    public void AllowsRepeat_OnlyForMovement()
    {
        Assert.IsTrue(ScreenKeyMap.AllowsRepeat(NavigationCommand.Up));
        Assert.IsTrue(ScreenKeyMap.AllowsRepeat(NavigationCommand.Down));
        Assert.IsTrue(ScreenKeyMap.AllowsRepeat(NavigationCommand.Left));
        Assert.IsTrue(ScreenKeyMap.AllowsRepeat(NavigationCommand.Right));
        Assert.IsFalse(ScreenKeyMap.AllowsRepeat(NavigationCommand.Confirm));
        Assert.IsFalse(ScreenKeyMap.AllowsRepeat(NavigationCommand.Back));
    }
}
