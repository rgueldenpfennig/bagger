using System.Numerics;
using Bagger.Core.Input;
using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class GamepadMapTests
{
    private static readonly GamepadMap Map = GamepadMap.Default;

    private static ActionFrame Read(GamepadState state) => Map.Read(GamepadState.Idle, state);

    // The issue's table, with the standard mapping's y axis pointing down.
    [TestMethod]
    public void Default_LeftStick_SwingsAndMovesTheStick()
    {
        Assert.AreEqual(1f, Read(GamepadState.Create(leftStick: new(-1, 0))).Swing, "← swings left.");
        Assert.AreEqual(-1f, Read(GamepadState.Create(leftStick: new(1, 0))).Swing, "→ swings right.");
        Assert.AreEqual(1f, Read(GamepadState.Create(leftStick: new(0, -1))).Stick, "↑ pushes the stick out.");
        Assert.AreEqual(-1f, Read(GamepadState.Create(leftStick: new(0, 1))).Stick, "↓ pulls the stick in.");
    }

    [TestMethod]
    public void Default_RightStick_MovesTheBoomAndTheTool()
    {
        Assert.AreEqual(-1f, Read(GamepadState.Create(rightStick: new(0, -1))).Boom, "↑ lowers the boom.");
        Assert.AreEqual(1f, Read(GamepadState.Create(rightStick: new(0, 1))).Boom, "↓ raises the boom.");
        Assert.AreEqual(-1f, Read(GamepadState.Create(rightStick: new(-1, 0))).Tool, "← curls the tool.");
        Assert.AreEqual(1f, Read(GamepadState.Create(rightStick: new(1, 0))).Tool, "→ dumps the tool.");
    }

    [TestMethod]
    public void Default_TriggersDriveAnalog()
    {
        Assert.AreEqual(1f, Read(GamepadState.WithButtons(GamepadButton.RightTrigger)).Drive);
        Assert.AreEqual(-1f, Read(GamepadState.WithButtons(GamepadButton.LeftTrigger)).Drive);
        var half = Read(GamepadState.Create(buttonValues: [(GamepadButton.RightTrigger, 0.525f)]));
        Assert.AreEqual(0.5f, half.Drive, 1e-5f);
    }

    [TestMethod]
    public void Default_BumpersTurn()
    {
        Assert.AreEqual(-1f, Read(GamepadState.WithButtons(GamepadButton.RightBumper)).Turn, "RB turns right.");
        Assert.AreEqual(1f, Read(GamepadState.WithButtons(GamepadButton.LeftBumper)).Turn, "LB turns left.");
    }

    [TestMethod]
    [DataRow(GamepadButton.Y, ControlAction.ChangeTool)]
    [DataRow(GamepadButton.X, ControlAction.CameraMode)]
    [DataRow(GamepadButton.Back, ControlAction.Garage)]
    [DataRow(GamepadButton.Start, ControlAction.Pause)]
    public void Default_Buttons_PressTheirAction(GamepadButton button, ControlAction action)
    {
        var frame = Read(GamepadState.WithButtons(button));

        Assert.IsTrue(frame.WasPressed(action));
        Assert.IsTrue(frame.IsHeld(action));
        Assert.AreEqual(ActionSet.Empty.With(action), frame.Pressed, "Nothing else is pressed.");
    }

    [TestMethod]
    public void Default_KeyHelpHasNoInput()
    {
        Assert.IsEmpty(Map.InputsFor(ControlAction.KeyHelp));
    }

    [TestMethod]
    public void Read_IdlePad_GivesNoActions()
    {
        Assert.AreEqual(ActionFrame.None, Read(GamepadState.Idle));
        Assert.AreEqual(ActionFrame.None, Map.Read(GamepadState.Disconnected, GamepadState.Disconnected));
    }

    [TestMethod]
    public void Read_StickInsideTheDeadZone_GivesNoAxis()
    {
        Assert.AreEqual(ActionFrame.None, Read(GamepadState.Create(leftStick: new(0.1f, -0.1f), rightStick: new(0, 0.14f))));
    }

    [TestMethod]
    public void Read_PartialDeflection_GivesAPartialAxis()
    {
        // Halfway between the dead zone's edge and full deflection.
        var frame = Read(GamepadState.Create(leftStick: new(-0.575f, 0)));

        Assert.AreEqual(0.5f, frame.Swing, 1e-5f);
        Assert.IsFalse(Read(GamepadState.Create(leftStick: new(-0.5f, 0))).IsHeld(ControlAction.SwingLeft), "Held only from half the travel.");
        Assert.IsTrue(Read(GamepadState.Create(leftStick: new(-0.6f, 0))).IsHeld(ControlAction.SwingLeft));
    }

    [TestMethod]
    public void Read_HeldButton_IsPressedOnlyInTheFirstReading()
    {
        var down = GamepadState.WithButtons(GamepadButton.Y);

        var second = Map.Read(down, down);

        Assert.IsTrue(second.IsHeld(ControlAction.ChangeTool));
        Assert.IsFalse(second.WasPressed(ControlAction.ChangeTool));
    }

    [TestMethod]
    public void Value_TakesTheLargestOfSeveralInputs()
    {
        var map = new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>>
        {
            [ControlAction.BoomRaise] = [GamepadInput.DPadUp, GamepadInput.RightStickUp, GamepadInput.DPadUp],
        });
        var state = GamepadState.Create(rightStick: new(0, -0.575f));

        Assert.AreEqual(0.5f, map.Value(ControlAction.BoomRaise, state), 1e-5f);
        Assert.AreEqual(1f, map.Value(ControlAction.BoomRaise, GamepadState.WithButtons(GamepadButton.DPadUp)));
        Assert.HasCount(2, map.InputsFor(ControlAction.BoomRaise), "Duplicates are removed.");
        Assert.AreEqual(0f, map.Value(ControlAction.BoomLower, state), "Unbound actions are 0.");
    }

    [TestMethod]
    public void Value_EveryStickDirection_ReadsOnlyItsHalfAxis()
    {
        var state = GamepadState.Create(leftStick: new(-1, 0), rightStick: new(0, 1));

        Assert.AreEqual(1f, Map.Value(GamepadInput.LeftStickLeft, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.LeftStickRight, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.LeftStickUp, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.LeftStickDown, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.RightStickLeft, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.RightStickRight, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.RightStickUp, state));
        Assert.AreEqual(1f, Map.Value(GamepadInput.RightStickDown, state));
        Assert.AreEqual(0f, Map.Value(GamepadInput.A, state));
    }

    [TestMethod]
    public void Constructor_RejectsInvalidArguments()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new GamepadMap(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>> { [ControlAction.Pause] = null! }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>> { [ControlAction.Pause] = [(GamepadInput)42] }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>>(), stickDeadZone: 1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GamepadMap(new Dictionary<ControlAction, IReadOnlyList<GamepadInput>>(), triggerDeadZone: -1f));
    }

    [TestMethod]
    public void Constructor_UsesTheGivenDeadZones()
    {
        var bindings = Enum.GetValues<ControlAction>().ToDictionary(action => action, Map.InputsFor);
        var map = new GamepadMap(bindings, stickDeadZone: 0.5f, triggerDeadZone: 0.5f);

        Assert.AreEqual(0f, map.Read(GamepadState.Idle, GamepadState.Create(leftStick: new(-0.4f, 0))).Swing);
        Assert.AreEqual(0f, map.Read(GamepadState.Idle, GamepadState.Create(buttonValues: [(GamepadButton.RightTrigger, 0.4f)])).Drive);
        Assert.AreEqual(0.5f, map.StickDeadZone);
        Assert.AreEqual(0.5f, map.TriggerDeadZone);
    }

    [TestMethod]
    public void HasActivity_ButtonGoingDown_Counts()
    {
        Assert.IsTrue(Map.HasActivity(GamepadState.Idle, GamepadState.WithButtons(GamepadButton.A)));
        Assert.IsFalse(Map.HasActivity(GamepadState.WithButtons(GamepadButton.A), GamepadState.WithButtons(GamepadButton.A)), "Holding still does not count.");
    }

    [TestMethod]
    public void HasActivity_SticksAndTriggersLeavingTheirDeadZone_Count()
    {
        Assert.IsTrue(Map.HasActivity(GamepadState.Idle, GamepadState.Create(leftStick: new(0.3f, 0))));
        Assert.IsTrue(Map.HasActivity(GamepadState.Idle, GamepadState.Create(rightStick: new(0, -0.3f))));
        Assert.IsTrue(Map.HasActivity(GamepadState.Idle, GamepadState.Create(buttonValues: [(GamepadButton.LeftTrigger, 0.2f)])));
        Assert.IsTrue(Map.HasActivity(GamepadState.Idle, GamepadState.Create(buttonValues: [(GamepadButton.RightTrigger, 0.2f)])));
    }

    [TestMethod]
    public void HasActivity_NoiseInsideTheDeadZonesAndDisconnects_DoNotCount()
    {
        var noise = GamepadState.Create(leftStick: new(0.1f, 0.05f), rightStick: new(-0.1f, 0), (GamepadButton.LeftTrigger, 0.03f));

        Assert.IsFalse(Map.HasActivity(GamepadState.Idle, noise));
        Assert.IsFalse(Map.HasActivity(GamepadState.WithButtons(GamepadButton.A), GamepadState.Disconnected));
        var held = GamepadState.Create(leftStick: new(0.8f, 0));
        Assert.IsFalse(Map.HasActivity(held, held));
    }

    [TestMethod]
    public void Bindings_NameTheDefaultInputs()
    {
        var bindings = new GamepadBindings(Map);
        var en = Translations.For("en");

        Assert.AreEqual(InputDevice.Gamepad, bindings.Device);
        CollectionAssert.AreEqual(new[] { "Left stick ←" }, bindings.LabelsFor(ControlAction.SwingLeft, en).ToArray());
        CollectionAssert.AreEqual(new[] { "Right stick ↑" }, bindings.LabelsFor(ControlAction.BoomLower, en).ToArray());
        CollectionAssert.AreEqual(new[] { "RT" }, bindings.LabelsFor(ControlAction.DriveForward, en).ToArray());
        CollectionAssert.AreEqual(new[] { "Start" }, bindings.LabelsFor(ControlAction.Pause, en).ToArray());
        Assert.IsEmpty(bindings.LabelsFor(ControlAction.KeyHelp, en));
        Assert.AreSame(Map, bindings.GamepadMap);
        Assert.ThrowsExactly<ArgumentNullException>(() => new GamepadBindings(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => bindings.LabelsFor(ControlAction.Pause, null!));
    }

    [TestMethod]
    [DataRow(GamepadInput.A, "A")]
    [DataRow(GamepadInput.B, "B")]
    [DataRow(GamepadInput.X, "X")]
    [DataRow(GamepadInput.Y, "Y")]
    [DataRow(GamepadInput.LeftBumper, "LB")]
    [DataRow(GamepadInput.RightBumper, "RB")]
    [DataRow(GamepadInput.LeftTrigger, "LT")]
    [DataRow(GamepadInput.RightTrigger, "RT")]
    [DataRow(GamepadInput.LeftStickPress, "L3")]
    [DataRow(GamepadInput.RightStickPress, "R3")]
    [DataRow(GamepadInput.Back, "Back")]
    [DataRow(GamepadInput.Start, "Start")]
    [DataRow(GamepadInput.Home, "Home")]
    [DataRow(GamepadInput.DPadUp, "Steuerkreuz ↑")]
    [DataRow(GamepadInput.DPadDown, "Steuerkreuz ↓")]
    [DataRow(GamepadInput.DPadLeft, "Steuerkreuz ←")]
    [DataRow(GamepadInput.DPadRight, "Steuerkreuz →")]
    [DataRow(GamepadInput.LeftStickLeft, "Linker Stick ←")]
    [DataRow(GamepadInput.LeftStickRight, "Linker Stick →")]
    [DataRow(GamepadInput.LeftStickUp, "Linker Stick ↑")]
    [DataRow(GamepadInput.LeftStickDown, "Linker Stick ↓")]
    [DataRow(GamepadInput.RightStickLeft, "Rechter Stick ←")]
    [DataRow(GamepadInput.RightStickRight, "Rechter Stick →")]
    [DataRow(GamepadInput.RightStickUp, "Rechter Stick ↑")]
    [DataRow(GamepadInput.RightStickDown, "Rechter Stick ↓")]
    public void Labels_NameEveryInput(GamepadInput input, string expected)
    {
        Assert.AreEqual(expected, GamepadLabels.For(input, Translations.For("de")));
    }

    [TestMethod]
    [DataRow(GamepadInput.A, "✕")]
    [DataRow(GamepadInput.B, "○")]
    [DataRow(GamepadInput.X, "□")]
    [DataRow(GamepadInput.Y, "△")]
    [DataRow(GamepadInput.LeftBumper, "L1")]
    [DataRow(GamepadInput.RightBumper, "R1")]
    [DataRow(GamepadInput.LeftTrigger, "L2")]
    [DataRow(GamepadInput.RightTrigger, "R2")]
    [DataRow(GamepadInput.Back, "Create")]
    [DataRow(GamepadInput.Start, "Options")]
    [DataRow(GamepadInput.Home, "PS")]
    [DataRow(GamepadInput.LeftStickPress, "L3")]
    [DataRow(GamepadInput.DPadUp, "Steuerkreuz ↑")]
    [DataRow(GamepadInput.RightStickLeft, "Rechter Stick ←")]
    public void Labels_PlayStationStyle_NameTheButtonsPrintedOnThePad(GamepadInput input, string expected)
    {
        Assert.AreEqual(expected, GamepadLabels.For(input, Translations.For("de"), GamepadStyle.PlayStation));
    }

    [TestMethod]
    public void Bindings_PlayStationStyle_NameTheDefaultInputsAsPrintedOnThePad()
    {
        var bindings = new GamepadBindings(Map, GamepadStyle.PlayStation);
        var en = Translations.For("en");

        Assert.AreEqual(GamepadStyle.PlayStation, bindings.Style);
        CollectionAssert.AreEqual(new[] { "□" }, bindings.LabelsFor(ControlAction.CameraMode, en).ToArray());
        CollectionAssert.AreEqual(new[] { "△" }, bindings.LabelsFor(ControlAction.ChangeTool, en).ToArray());
        CollectionAssert.AreEqual(new[] { "R2" }, bindings.LabelsFor(ControlAction.DriveForward, en).ToArray());
        CollectionAssert.AreEqual(new[] { "Options" }, bindings.LabelsFor(ControlAction.Pause, en).ToArray());
        CollectionAssert.AreEqual(new[] { "Left stick ←" }, bindings.LabelsFor(ControlAction.SwingLeft, en).ToArray());
    }

    [TestMethod]
    [DataRow("DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)", GamepadStyle.PlayStation)]
    [DataRow("054c-0ce6-DualSense Wireless Controller", GamepadStyle.PlayStation)]
    [DataRow("DualSense Wireless Controller", GamepadStyle.PlayStation)]
    [DataRow("Wireless Controller (STANDARD GAMEPAD Vendor: 054C Product: 09cc)", GamepadStyle.PlayStation)]
    [DataRow("DUALSHOCK 4 Wireless Controller", GamepadStyle.PlayStation)]
    [DataRow("PLAYSTATION(R)3 Controller", GamepadStyle.PlayStation)]
    [DataRow("Xbox Wireless Controller (STANDARD GAMEPAD Vendor: 045e Product: 0b13)", GamepadStyle.Standard)]
    [DataRow("Pro Controller (STANDARD GAMEPAD Vendor: 057e Product: 2009)", GamepadStyle.Standard)]
    [DataRow("", GamepadStyle.Standard)]
    [DataRow(null, GamepadStyle.Standard)]
    public void Styles_FromId_RecognizesSonyPads(string? id, GamepadStyle expected)
    {
        Assert.AreEqual(expected, GamepadStyles.FromId(id));
    }

    [TestMethod]
    public void Labels_RejectUnknownInputsAndMissingTexts()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => GamepadLabels.For((GamepadInput)42, Translations.For("en")));
        Assert.ThrowsExactly<ArgumentNullException>(() => GamepadLabels.For(GamepadInput.A, null!));
    }

    [TestMethod]
    public void Read_RejectsNulls()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Map.Read(null!, GamepadState.Idle));
        Assert.ThrowsExactly<ArgumentNullException>(() => Map.Read(GamepadState.Idle, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Map.HasActivity(null!, GamepadState.Idle));
        Assert.ThrowsExactly<ArgumentNullException>(() => Map.HasActivity(GamepadState.Idle, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Map.Value(GamepadInput.A, null!));
    }

    [TestMethod]
    public void Value_EveryButton_ReadsItsOwnValue()
    {
        foreach (var button in Enum.GetValues<GamepadButton>())
        {
            var state = GamepadState.Create(Vector2.Zero, Vector2.Zero, (button, 1f));

            Assert.AreEqual(1f, Map.Value((GamepadInput)button, state), button.ToString());
        }
    }
}
