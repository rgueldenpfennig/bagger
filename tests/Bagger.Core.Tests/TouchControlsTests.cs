using System.Numerics;
using Bagger.Core.Input;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class TouchJoystickTests
{
    private static readonly TouchControlBounds Stick = new(TouchControlId.LeftStick, 100, 200, 160, 160); // center (180, 280), radius 80

    [TestMethod]
    public void Offset_AtTheCenter_IsZero()
    {
        Assert.AreEqual(Vector2.Zero, TouchJoystick.Offset(Stick, 180, 280));
    }

    [TestMethod]
    public void Offset_AtTheEdge_IsOneRadius()
    {
        Assert.AreEqual(new Vector2(0, -1), TouchJoystick.Offset(Stick, 180, 200), "Up on screen is −y.");
        Assert.AreEqual(new Vector2(1, 0), TouchJoystick.Offset(Stick, 260, 280));
    }

    [TestMethod]
    public void Offset_BeyondTheRadius_IsClampedInItsDirection()
    {
        var offset = TouchJoystick.Offset(Stick, 180 + 300, 280 + 400);

        Assert.AreEqual(1f, offset.Length(), 1e-5f);
        Assert.AreEqual(0.6f, offset.X, 1e-5f);
        Assert.AreEqual(0.8f, offset.Y, 1e-5f);
    }

    [TestMethod]
    public void Offset_OfAnInvalidPosition_IsZero()
    {
        Assert.AreEqual(Vector2.Zero, TouchJoystick.Offset(Stick, float.NaN, 280));
    }

    [TestMethod]
    public void Deflection_InsideTheDeadZone_IsZero()
    {
        Assert.AreEqual(Vector2.Zero, TouchJoystick.Deflection(new(0.1f, -0.1f)));
    }

    [TestMethod]
    public void Deflection_AtFullOffset_IsOne_WithYUp()
    {
        Assert.AreEqual(new Vector2(0, 1), TouchJoystick.Deflection(new(0, -1)), "Pushing up gives +1.");
        Assert.AreEqual(new Vector2(-1, 0), TouchJoystick.Deflection(new(-1, 0)));
    }

    [TestMethod]
    public void Deflection_IsRescaledFromTheDeadZone()
    {
        var half = TouchControls.DeadZone + ((1 - TouchControls.DeadZone) / 2);

        Assert.AreEqual(0.5f, TouchJoystick.Deflection(new(half, 0)).X, 1e-5f);
    }
}

[TestClass]
public sealed class TouchControlsTests
{
    private static readonly TouchLayout Layout = TouchLayout.Create(844, 390);

    private static TouchControls Create() => new(Layout);

    private static Vector2 CenterOf(TouchControlId id) => Layout[id].Center;

    private static float RadiusOf(TouchControlId id) => Layout[id].Radius;

    private static PointerInput Touch(int id, PointerPhase phase, Vector2 at) => new(id, phase, at.X, at.Y, PointerKind.Touch);

    private static void Tap(TouchControls controls, int id, TouchControlId control)
    {
        controls.Handle(Touch(id, PointerPhase.Down, CenterOf(control)));
        controls.Handle(Touch(id, PointerPhase.Up, CenterOf(control)));
    }

    [TestMethod]
    public void Read_WithoutTouches_IsNone()
    {
        Assert.AreEqual(ActionFrame.None, Create().Read());
    }

    [TestMethod]
    public void LeftStick_DraggedLeft_SwingsLeft()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.LeftStick);

        controls.Handle(Touch(1, PointerPhase.Down, center));
        controls.Handle(Touch(1, PointerPhase.Move, center - new Vector2(RadiusOf(TouchControlId.LeftStick), 0)));

        var frame = controls.Read();
        Assert.AreEqual(1f, frame.Swing, 1e-5f, "← swings left (positive), as on a gamepad.");
        Assert.AreEqual(0f, frame.Drive);
        Assert.AreEqual(new Vector2(-1, 0), controls.LeftKnob);
    }

    [TestMethod]
    public void LeftStick_DraggedUp_PushesTheStickOut_InWorkMode()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.LeftStick);

        controls.Handle(Touch(1, PointerPhase.Down, center));
        controls.Handle(Touch(1, PointerPhase.Move, center - new Vector2(0, 500)));

        Assert.AreEqual(1f, controls.Read().Stick, 1e-5f, "Beyond the radius still gives full deflection.");
    }

    [TestMethod]
    public void LeftStick_NearTheCenter_IsInTheDeadZone()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.LeftStick);

        controls.Handle(Touch(1, PointerPhase.Down, center + new Vector2(RadiusOf(TouchControlId.LeftStick) * 0.1f, 0)));

        Assert.AreEqual(ActionFrame.None, controls.Read());
    }

    [TestMethod]
    public void RightStick_MovesBoomAndTool()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.RightStick);
        var radius = RadiusOf(TouchControlId.RightStick);

        controls.Handle(Touch(1, PointerPhase.Down, center + new Vector2(radius, -radius) * 0.6f));

        var frame = controls.Read();
        Assert.IsLessThan(0f, frame.Boom, "↑ lowers the boom.");
        Assert.IsGreaterThan(0f, frame.Tool, "→ dumps.");
    }

    [TestMethod]
    public void ModeButton_SwitchesTheLeftStickToDriving()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.LeftStick);
        var radius = RadiusOf(TouchControlId.LeftStick);

        Tap(controls, 1, TouchControlId.Mode);
        controls.Handle(Touch(2, PointerPhase.Down, center - (new Vector2(radius, radius) * 0.6f)));

        var frame = controls.Read();
        Assert.AreEqual(TouchMode.Drive, controls.Mode);
        Assert.IsGreaterThan(0f, frame.Drive, "↑ drives forward.");
        Assert.IsGreaterThan(0f, frame.Turn, "← turns left.");
        Assert.AreEqual(0f, frame.Swing);
        Assert.AreEqual(0f, frame.Stick);
    }

    [TestMethod]
    public void ModeButton_TappedTwice_IsBackToWork()
    {
        var controls = Create();

        Tap(controls, 1, TouchControlId.Mode);
        Tap(controls, 1, TouchControlId.Mode);

        Assert.AreEqual(TouchMode.Work, controls.Mode);
    }

    [TestMethod]
    public void Map_DriveAndWork_GiveDifferentActionsForTheLeftStick()
    {
        Span<float> work = stackalloc float[ActionFrame.ActionCount];
        Span<float> drive = stackalloc float[ActionFrame.ActionCount];

        TouchControls.Map(TouchMode.Work, new(1, 1), new(-1, -1), work);
        TouchControls.Map(TouchMode.Drive, new(1, 1), new(-1, -1), drive);

        Assert.AreEqual(1f, work[(int)ControlAction.SwingRight]);
        Assert.AreEqual(1f, work[(int)ControlAction.StickOut]);
        Assert.AreEqual(0f, work[(int)ControlAction.DriveForward]);
        Assert.AreEqual(1f, drive[(int)ControlAction.TurnRight]);
        Assert.AreEqual(1f, drive[(int)ControlAction.DriveForward]);
        Assert.AreEqual(0f, drive[(int)ControlAction.SwingRight]);
        foreach (var values in new[] { work.ToArray(), drive.ToArray() })
        {
            Assert.AreEqual(1f, values[(int)ControlAction.BoomRaise], "The right stick keeps boom and tool in both modes.");
            Assert.AreEqual(1f, values[(int)ControlAction.ToolCurl]);
        }
    }

    [TestMethod]
    public void Buttons_ArePressedOnce_AndHeldUntilReleased()
    {
        var controls = Create();

        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.ChangeTool)));
        var first = controls.Read();
        var second = controls.Read();

        Assert.IsTrue(first.WasPressed(ControlAction.ChangeTool));
        Assert.IsTrue(first.IsHeld(ControlAction.ChangeTool));
        Assert.IsFalse(second.WasPressed(ControlAction.ChangeTool));
        Assert.IsTrue(second.IsHeld(ControlAction.ChangeTool));
        Assert.IsTrue(controls.IsActive(TouchControlId.ChangeTool));

        controls.Handle(Touch(1, PointerPhase.Up, CenterOf(TouchControlId.ChangeTool)));

        Assert.IsFalse(controls.Read().IsHeld(ControlAction.ChangeTool));
        Assert.AreEqual(0, controls.ActiveControls);
    }

    [TestMethod]
    [DataRow(TouchControlId.ChangeTool, ControlAction.ChangeTool)]
    [DataRow(TouchControlId.Camera, ControlAction.CameraMode)]
    [DataRow(TouchControlId.Garage, ControlAction.Garage)]
    [DataRow(TouchControlId.Pause, ControlAction.Pause)]
    public void Button_PressesItsAction(TouchControlId button, ControlAction action)
    {
        var controls = Create();

        Tap(controls, 1, button);

        Assert.IsTrue(controls.Read().WasPressed(action));
        Assert.AreEqual(action, TouchControls.ActionFor(button));
    }

    [TestMethod]
    public void TwoTouches_OnBothSticks_WorkAtTheSameTime()
    {
        var controls = Create();
        var left = CenterOf(TouchControlId.LeftStick);
        var right = CenterOf(TouchControlId.RightStick);

        controls.Handle(Touch(1, PointerPhase.Down, left));
        controls.Handle(Touch(2, PointerPhase.Down, right));
        controls.Handle(Touch(1, PointerPhase.Move, left - new Vector2(200, 0)));
        controls.Handle(Touch(2, PointerPhase.Move, right + new Vector2(0, 200)));
        controls.Handle(Touch(3, PointerPhase.Down, CenterOf(TouchControlId.Camera)));

        var frame = controls.Read();
        Assert.AreEqual(1f, frame.Swing, 1e-5f);
        Assert.AreEqual(1f, frame.Boom, 1e-5f, "↓ raises the boom.");
        Assert.IsTrue(frame.WasPressed(ControlAction.CameraMode), "A button works while both sticks are held.");
        Assert.AreEqual(3, controls.BoundPointers);
    }

    [TestMethod]
    public void MovingTouch_StaysBoundToItsStick_OverOtherControls()
    {
        var controls = Create();

        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.LeftStick)));
        controls.Handle(Touch(1, PointerPhase.Move, CenterOf(TouchControlId.RightStick)));
        controls.Handle(Touch(1, PointerPhase.Move, CenterOf(TouchControlId.Mode)));

        var frame = controls.Read();
        Assert.IsLessThan(0f, frame.Swing, "Still the left stick, deflected to the right.");
        Assert.AreEqual(0f, frame.Boom, "The right stick is not grabbed on the way.");
        Assert.AreEqual(TouchMode.Work, controls.Mode, "Sliding over the mode button does not press it.");
        Assert.AreEqual(1 << (int)TouchControlId.LeftStick, controls.ActiveControls);
    }

    [TestMethod]
    public void TouchStartingOnNoControl_ControlsNothing_WhenItMovesOntoOne()
    {
        var controls = Create();

        controls.Handle(Touch(1, PointerPhase.Down, new(Layout.Width / 2, Layout.Height / 2)));
        controls.Handle(Touch(1, PointerPhase.Move, CenterOf(TouchControlId.LeftStick) + new Vector2(30, 0)));

        Assert.AreEqual(ActionFrame.None, controls.Read());
        Assert.AreEqual(0, controls.BoundPointers);
    }

    [TestMethod]
    public void SecondTouch_OnAHeldStick_IsIgnored()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.LeftStick);

        controls.Handle(Touch(1, PointerPhase.Down, center - new Vector2(RadiusOf(TouchControlId.LeftStick), 0)));
        controls.Handle(Touch(2, PointerPhase.Down, center));
        controls.Handle(Touch(2, PointerPhase.Up, center));

        Assert.AreEqual(1f, controls.Read().Swing, 1e-5f, "The first touch keeps the stick.");
    }

    [TestMethod]
    public void ReleasingAStick_CentersIt()
    {
        var controls = Create();
        var center = CenterOf(TouchControlId.RightStick);

        controls.Handle(Touch(1, PointerPhase.Down, center + new Vector2(0, 60)));
        Assert.AreNotEqual(Vector2.Zero, controls.RightKnob);
        controls.Handle(Touch(1, PointerPhase.Cancel, center + new Vector2(0, 60)));

        Assert.AreEqual(ActionFrame.None, controls.Read());
        Assert.AreEqual(Vector2.Zero, controls.RightKnob);
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse)]
    [DataRow(PointerKind.Pen)]
    public void NonTouchPointers_AreIgnored(PointerKind kind)
    {
        var controls = Create();
        var at = CenterOf(TouchControlId.Pause);

        controls.Handle(new PointerInput(1, PointerPhase.Down, at.X, at.Y, kind));

        Assert.AreEqual(ActionFrame.None, controls.Read());
    }

    [TestMethod]
    public void ReleaseAll_ForgetsTouchesAndPresses()
    {
        var controls = Create();
        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.LeftStick) + new Vector2(60, 0)));
        controls.Handle(Touch(2, PointerPhase.Down, CenterOf(TouchControlId.Pause)));

        controls.ReleaseAll();
        controls.Handle(Touch(1, PointerPhase.Move, CenterOf(TouchControlId.LeftStick) + new Vector2(60, 0)));

        Assert.AreEqual(ActionFrame.None, controls.Read());
        Assert.AreEqual(0, controls.ActiveControls);
    }

    [TestMethod]
    public void SetLayout_ReleasesEveryTouch()
    {
        var controls = Create();
        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.LeftStick) + new Vector2(60, 0)));
        var tablet = TouchLayout.Create(1024, 768);

        controls.SetLayout(tablet);

        Assert.AreSame(tablet, controls.Layout);
        Assert.AreEqual(0, controls.BoundPointers);
        Assert.AreEqual(ActionFrame.None, controls.Read());
    }

    [TestMethod]
    public void RepeatedDown_OfTheSamePointer_RebindsIt()
    {
        var controls = Create();

        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.LeftStick)));
        controls.Handle(Touch(1, PointerPhase.Down, CenterOf(TouchControlId.RightStick)));

        Assert.AreEqual(1 << (int)TouchControlId.RightStick, controls.ActiveControls);
    }
}

[TestClass]
public sealed class TouchLayoutTests
{
    public static IEnumerable<object[]> Viewports =>
    [
        [568f, 320f], // small phone
        [640f, 360f],
        [844f, 390f], // phone
        [932f, 430f], // large phone
        [1024f, 768f], // tablet
        [1366f, 1024f], // large tablet
        [1280f, 720f], // desktop window with a touch screen
    ];

    [TestMethod]
    [DynamicData(nameof(Viewports))]
    public void Controls_AreAtLeast44Pixels(float width, float height)
    {
        foreach (var control in TouchLayout.Create(width, height).Controls)
        {
            Assert.IsGreaterThanOrEqualTo(TouchLayout.MinSize, control.Width, $"{control.Id} width");
            Assert.IsGreaterThanOrEqualTo(TouchLayout.MinSize, control.Height, $"{control.Id} height");
        }
    }

    [TestMethod]
    [DynamicData(nameof(Viewports))]
    public void Controls_DoNotOverlap_AndFitTheViewport(float width, float height)
    {
        var layout = TouchLayout.Create(width, height);
        var controls = layout.Controls;
        for (var i = 0; i < controls.Count; i++)
        {
            var control = controls[i];
            Assert.IsTrue(control.X >= 0 && control.Y >= 0 && control.Right <= width && control.Bottom <= height, $"{control} is inside {width}×{height}.");
            for (var j = i + 1; j < controls.Count; j++)
            {
                Assert.IsFalse(control.Overlaps(controls[j]), $"{control} overlaps {controls[j]}.");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Viewports))]
    public void Controls_LeaveTheHudFree(float width, float height)
    {
        var layout = TouchLayout.Create(width, height);

        foreach (var control in layout.Controls)
        {
            Assert.IsFalse(layout.CoversHud(control), $"{control} covers the HUD.");
        }
    }

    [TestMethod]
    public void Joysticks_SitInTheLowerCorners_LikeACab()
    {
        var layout = TouchLayout.Create(844, 390);

        Assert.IsLessThan(844 / 2f, layout[TouchControlId.LeftStick].Right);
        Assert.IsGreaterThan(844 / 2f, layout[TouchControlId.RightStick].X);
        Assert.AreEqual(390 - TouchLayout.EdgeMargin, layout[TouchControlId.LeftStick].Bottom);
        Assert.AreEqual(layout[TouchControlId.LeftStick].Y, layout[TouchControlId.RightStick].Y);
        Assert.IsTrue(layout[TouchControlId.LeftStick].IsJoystick);
        Assert.IsFalse(layout[TouchControlId.Pause].IsJoystick);
    }

    [TestMethod]
    public void JoystickRadius_GrowsWithTheScreen_WithinLimits()
    {
        Assert.AreEqual(TouchLayout.MinJoystickRadius, TouchLayout.Create(300, 200).Controls[0].Radius);
        Assert.AreEqual(78f, TouchLayout.Create(844, 390).Controls[0].Radius, 1e-4f);
        Assert.AreEqual(TouchLayout.MaxJoystickRadius, TouchLayout.Create(1366, 1024).Controls[0].Radius);
    }

    [TestMethod]
    public void HitTest_FindsTheControlUnderATouch()
    {
        var layout = TouchLayout.Create(844, 390);
        var stick = layout[TouchControlId.LeftStick];

        Assert.AreEqual(TouchControlId.LeftStick, layout.HitTest(stick.Center.X, stick.Center.Y));
        Assert.IsNull(layout.HitTest(stick.X + 1, stick.Y + 1), "The corner of the square is outside the round stick.");
        Assert.AreEqual(TouchControlId.Pause, layout.HitTest(layout[TouchControlId.Pause].X, layout[TouchControlId.Pause].Y));
        Assert.IsNull(layout.HitTest(422, 195));
    }

    [TestMethod]
    [DataRow(0f, 390f)]
    [DataRow(844f, -1f)]
    [DataRow(float.NaN, 390f)]
    [DataRow(844f, float.PositiveInfinity)]
    public void Create_RejectsInvalidSizes(float width, float height)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TouchLayout.Create(width, height));
    }
}

[TestClass]
public sealed class PointerInputTests
{
    [TestMethod]
    public void Decode_ReadsEachEvent()
    {
        var events = new PointerInput[2];

        var count = PointerInput.Decode([7, 0, 10.5, 20, 2, 8, 2, 30, 40, 0], events);

        Assert.AreEqual(2, count);
        Assert.AreEqual(new PointerInput(7, PointerPhase.Down, 10.5f, 20, PointerKind.Touch), events[0]);
        Assert.AreEqual(new PointerInput(8, PointerPhase.Up, 30, 40, PointerKind.Mouse), events[1]);
    }

    [TestMethod]
    public void Decode_UnknownKind_IsAMouse()
    {
        var events = new PointerInput[1];

        PointerInput.Decode([1, 1, 0, 0, 9], events);

        Assert.AreEqual(PointerKind.Mouse, events[0].Kind);
    }

    [TestMethod]
    public void Decode_Empty_GivesNoEvents()
    {
        Assert.AreEqual(0, PointerInput.Decode([], []));
    }

    [TestMethod]
    public void Decode_RejectsBrokenInput()
    {
        var events = new PointerInput[4];

        Assert.ThrowsExactly<ArgumentException>(() => PointerInput.Decode([1, 0, 0, 0], events), "Not whole events.");
        Assert.ThrowsExactly<ArgumentException>(() => PointerInput.Decode([1, 4, 0, 0, 2], events), "Unknown phase.");
        Assert.ThrowsExactly<ArgumentException>(() => PointerInput.Decode([1, 0, 0, 0, 2, 2, 0, 0, 0, 2], events.AsSpan(0, 1)), "Too little room.");
    }
}
