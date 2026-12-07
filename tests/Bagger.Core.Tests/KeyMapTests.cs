using Bagger.Core.Excavators;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class KeyMapTests
{
    private static InputState Held(params string[] keys) => new(new HashSet<string>(keys), new HashSet<string>());

    private static InputState Pressed(params string[] keys) => new(new HashSet<string>(keys), new HashSet<string>(keys));

    [TestMethod]
    [DataRow(ControlAction.DriveForward, new[] { "KeyW" })]
    [DataRow(ControlAction.DriveBackward, new[] { "KeyS" })]
    [DataRow(ControlAction.TurnLeft, new[] { "KeyA" })]
    [DataRow(ControlAction.TurnRight, new[] { "KeyD" })]
    [DataRow(ControlAction.SwingLeft, new[] { "KeyQ" })]
    [DataRow(ControlAction.SwingRight, new[] { "KeyE" })]
    [DataRow(ControlAction.BoomRaise, new[] { "KeyI", "ArrowUp" })]
    [DataRow(ControlAction.BoomLower, new[] { "KeyK", "ArrowDown" })]
    [DataRow(ControlAction.StickIn, new[] { "KeyJ", "ArrowLeft" })]
    [DataRow(ControlAction.StickOut, new[] { "KeyL", "ArrowRight" })]
    [DataRow(ControlAction.ToolCurl, new[] { "KeyU" })]
    [DataRow(ControlAction.ToolDump, new[] { "KeyO" })]
    [DataRow(ControlAction.ChangeTool, new[] { "KeyT" })]
    [DataRow(ControlAction.CameraMode, new[] { "KeyC" })]
    [DataRow(ControlAction.Garage, new[] { "KeyM" })]
    [DataRow(ControlAction.Pause, new[] { "Escape", "KeyP" })]
    public void Default_BindsTheDocumentedKeys(ControlAction action, string[] keys)
    {
        CollectionAssert.AreEqual(keys, KeyMap.Default.KeysFor(action).ToArray());
    }

    [TestMethod]
    public void Default_BindsEveryActionAndNoKeyTwice()
    {
        var keys = Enum.GetValues<ControlAction>().SelectMany(KeyMap.Default.KeysFor).ToArray();

        Assert.IsTrue(Enum.GetValues<ControlAction>().All(action => KeyMap.Default.KeysFor(action).Count > 0));
        Assert.HasCount(keys.Length, keys.Distinct());
        CollectionAssert.DoesNotContain(keys, "KeyH", "Reserved for the help overlay (#7).");
        CollectionAssert.DoesNotContain(keys, "Space", "Reserved for tool functions (#8, #9).");
        CollectionAssert.DoesNotContain(keys, "KeyX", "Reserved for tool functions (#8, #9).");
    }

    [TestMethod]
    public void IsHeld_AnyOfSeveralKeysTriggersTheAction()
    {
        Assert.IsTrue(KeyMap.Default.IsHeld(ControlAction.BoomRaise, Held("KeyI")));
        Assert.IsTrue(KeyMap.Default.IsHeld(ControlAction.BoomRaise, Held("ArrowUp")));
        Assert.IsTrue(KeyMap.Default.IsHeld(ControlAction.BoomRaise, Held("KeyI", "ArrowUp")));
        Assert.IsFalse(KeyMap.Default.IsHeld(ControlAction.BoomRaise, Held("KeyK")));
    }

    [TestMethod]
    public void Axis_OpposingKeysCancel()
    {
        Assert.AreEqual(1f, KeyMap.Default.Axis(ControlAction.DriveForward, ControlAction.DriveBackward, Held("KeyW")));
        Assert.AreEqual(-1f, KeyMap.Default.Axis(ControlAction.DriveForward, ControlAction.DriveBackward, Held("KeyS")));
        Assert.AreEqual(0f, KeyMap.Default.Axis(ControlAction.DriveForward, ControlAction.DriveBackward, Held("KeyW", "KeyS")));
        Assert.AreEqual(0f, KeyMap.Default.Axis(ControlAction.DriveForward, ControlAction.DriveBackward, InputState.None));
    }

    [TestMethod]
    public void Axis_TwoKeysForTheSameActionStillGiveOne()
    {
        Assert.AreEqual(1f, KeyMap.Default.Axis(ControlAction.BoomRaise, ControlAction.BoomLower, Held("KeyI", "ArrowUp")));
        Assert.AreEqual(0f, KeyMap.Default.Axis(ControlAction.BoomRaise, ControlAction.BoomLower, Held("KeyI", "ArrowDown")));
    }

    [TestMethod]
    public void WasPressed_IsEdgeTriggered()
    {
        Assert.IsTrue(KeyMap.Default.WasPressed(ControlAction.Pause, Pressed("KeyP")));
        Assert.IsFalse(KeyMap.Default.WasPressed(ControlAction.Pause, Held("KeyP")));
    }

    [TestMethod]
    public void CustomMap_UnboundActionsNeverFireAndDuplicatesCollapse()
    {
        var map = new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.DriveForward] = ["ArrowUp", "ArrowUp"],
        });

        CollectionAssert.AreEqual(new[] { "ArrowUp" }, map.KeysFor(ControlAction.DriveForward).ToArray());
        Assert.IsEmpty(map.KeysFor(ControlAction.DriveBackward));
        Assert.IsTrue(map.IsBound(ControlAction.DriveForward, "ArrowUp"));
        Assert.IsFalse(map.IsBound(ControlAction.DriveForward, "KeyW"));
        Assert.AreEqual(1f, map.Axis(ControlAction.DriveForward, ControlAction.DriveBackward, Held("ArrowUp", "KeyS")));
    }

    [TestMethod]
    public void Constructor_RejectsEmptyKeyCodes()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.Garage] = [""],
        }));
        Assert.ThrowsExactly<ArgumentNullException>(() => new KeyMap(new Dictionary<ControlAction, IReadOnlyList<string>>
        {
            [ControlAction.Garage] = null!,
        }));
    }

    [TestMethod]
    public void FromKeys_MapsEveryAxisWithJointSigns()
    {
        var input = ControlInput.FromKeys(Held("KeyW", "KeyD", "KeyQ", "KeyK", "KeyJ", "KeyO"), KeyMap.Default);

        Assert.AreEqual(new ControlInput(Drive: 1, Turn: -1, Swing: 1, Boom: -1, Stick: -1, Tool: 1), input);
        Assert.AreEqual(1f, input[JointKind.Swing]);
        Assert.AreEqual(-1f, input[JointKind.Boom]);
        Assert.AreEqual(-1f, input[JointKind.Stick]);
        Assert.AreEqual(1f, input[JointKind.Tool]);
    }

    [TestMethod]
    public void FromKeys_OppositeKeysGiveTheOtherSigns()
    {
        var input = ControlInput.FromKeys(Held("KeyS", "KeyA", "KeyE", "ArrowUp", "ArrowRight", "KeyU"), KeyMap.Default);

        Assert.AreEqual(new ControlInput(Drive: -1, Turn: 1, Swing: -1, Boom: 1, Stick: 1, Tool: -1), input);
    }

    [TestMethod]
    public void FromKeys_ButtonsFireOnlyOnPress()
    {
        var pressed = ControlInput.FromKeys(Pressed("KeyT", "KeyC"), KeyMap.Default);
        var held = ControlInput.FromKeys(Held("KeyT", "KeyC"), KeyMap.Default);

        Assert.IsTrue(pressed.ChangeTool);
        Assert.IsTrue(pressed.ToggleCamera);
        Assert.IsFalse(held.ChangeTool);
        Assert.IsFalse(held.ToggleCamera);
        Assert.AreEqual(ControlInput.None, ControlInput.FromKeys(InputState.None, KeyMap.Default));
    }

    [TestMethod]
    public void Indexer_RejectsUnknownJoints()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ControlInput.None[(JointKind)42]);
    }
}
