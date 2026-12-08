using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ActionFrameTests
{
    private static float[] Values(params (ControlAction Action, float Value)[] values)
    {
        var result = new float[ActionFrame.ActionCount];
        foreach (var (action, value) in values)
        {
            result[(int)action] = value;
        }

        return result;
    }

    [TestMethod]
    public void FromValues_AxisIsPositiveMinusNegative()
    {
        var frame = ActionFrame.FromValues(Values((ControlAction.SwingLeft, 0.25f), (ControlAction.BoomLower, 0.75f), (ControlAction.DriveForward, 1f), (ControlAction.DriveBackward, 1f)), ActionSet.Empty);

        Assert.AreEqual(0.25f, frame.Swing);
        Assert.AreEqual(-0.75f, frame.Boom);
        Assert.AreEqual(0f, frame.Drive, "Opposing inputs cancel.");
    }

    [TestMethod]
    public void FromValues_EveryAxisFollowsTheControlInputSigns()
    {
        var frame = ActionFrame.FromValues(
            Values((ControlAction.DriveForward, 1), (ControlAction.TurnRight, 1), (ControlAction.SwingLeft, 1), (ControlAction.BoomRaise, 1), (ControlAction.StickIn, 1), (ControlAction.ToolDump, 1)),
            ActionSet.Empty);

        Assert.AreEqual(new ControlInput(1, -1, 1, 1, -1, 1), frame.Controls);
    }

    [TestMethod]
    public void FromValues_ClampsValuesAndIgnoresNaN()
    {
        var frame = ActionFrame.FromValues(Values((ControlAction.StickOut, 3f), (ControlAction.ToolCurl, float.NaN)), ActionSet.Empty);

        Assert.AreEqual(1f, frame.Stick);
        Assert.AreEqual(0f, frame.Tool);
    }

    [TestMethod]
    public void FromValues_HeldFromHalfDeflection()
    {
        var frame = ActionFrame.FromValues(Values((ControlAction.TurnLeft, 0.49f), (ControlAction.TurnRight, 0.5f)), ActionSet.Empty);

        Assert.IsFalse(frame.IsHeld(ControlAction.TurnLeft));
        Assert.IsTrue(frame.IsHeld(ControlAction.TurnRight));
    }

    [TestMethod]
    public void FromValues_WrongLength_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => ActionFrame.FromValues(new float[3], ActionSet.Empty));
    }

    [TestMethod]
    public void Controls_CarryTheToolAndCameraPresses()
    {
        var pressed = ActionSet.Empty.With(ControlAction.ChangeTool).With(ControlAction.CameraMode);

        var controls = new ActionFrame(0, 0, 0, 0, 0, 0, pressed, pressed).Controls;

        Assert.IsTrue(controls.ChangeTool);
        Assert.IsTrue(controls.ToggleCamera);
    }

    [TestMethod]
    [DataRow(1f, -0.5f, 1f)]
    [DataRow(0.3f, -0.5f, -0.5f)]
    [DataRow(-1f, 0.2f, -1f)]
    [DataRow(0f, 0.6f, 0.6f)]
    [DataRow(0.5f, -0.5f, 0.5f)]
    public void Merge_LargerAbsoluteValueWins(float keyboard, float gamepad, float expected)
    {
        var first = new ActionFrame(keyboard, keyboard, keyboard, keyboard, keyboard, keyboard, ActionSet.Empty, ActionSet.Empty);
        var second = new ActionFrame(gamepad, gamepad, gamepad, gamepad, gamepad, gamepad, ActionSet.Empty, ActionSet.Empty);

        var merged = ActionFrame.Merge(first, second);

        Assert.AreEqual(new ControlInput(expected, expected, expected, expected, expected, expected), merged.Controls);
    }

    [TestMethod]
    public void Merge_CombinesHeldAndPressedActions()
    {
        var first = new ActionFrame(0, 0, 0, 0, 0, 0, ActionSet.Empty.With(ControlAction.DriveForward), ActionSet.Empty.With(ControlAction.Pause));
        var second = new ActionFrame(0, 0, 0, 0, 0, 0, ActionSet.Empty.With(ControlAction.TurnLeft), ActionSet.Empty.With(ControlAction.ChangeTool));

        var merged = ActionFrame.Merge(first, second);

        Assert.IsTrue(merged.IsHeld(ControlAction.DriveForward));
        Assert.IsTrue(merged.IsHeld(ControlAction.TurnLeft));
        Assert.IsTrue(merged.WasPressed(ControlAction.Pause));
        Assert.IsTrue(merged.WasPressed(ControlAction.ChangeTool));
        Assert.IsFalse(merged.WasPressed(ControlAction.Garage));
    }

    [TestMethod]
    public void ActionSet_SupportsUnionAndDifference()
    {
        var a = ActionSet.Empty.With(ControlAction.Pause).With(ControlAction.Garage);
        var b = ActionSet.Empty.With(ControlAction.Garage);

        Assert.IsTrue(ActionSet.Empty.IsEmpty);
        Assert.IsFalse(a.IsEmpty);
        Assert.AreEqual(a, ActionSet.BitwiseOr(b, ActionSet.Empty.With(ControlAction.Pause)));
        Assert.AreEqual(ActionSet.Empty.With(ControlAction.Pause), ActionSet.Subtract(a, b));
        Assert.IsTrue((a - a).IsEmpty);
        Assert.IsTrue((a | b).Contains(ControlAction.Garage));
        Assert.IsFalse((a - b).Contains(ControlAction.Garage));
    }

    [TestMethod]
    public void KeyMapRead_GivesFullAxesAndPressedActions()
    {
        var input = new InputState(new HashSet<string> { "KeyW", "KeyQ", "KeyE", "KeyT" }, new HashSet<string> { "KeyT" });

        var frame = KeyMap.Default.Read(input);

        Assert.AreEqual(1f, frame.Drive);
        Assert.AreEqual(0f, frame.Swing, "Q and E cancel.");
        Assert.IsTrue(frame.IsHeld(ControlAction.SwingLeft));
        Assert.IsTrue(frame.WasPressed(ControlAction.ChangeTool));
        Assert.IsFalse(frame.WasPressed(ControlAction.DriveForward));
    }
}
