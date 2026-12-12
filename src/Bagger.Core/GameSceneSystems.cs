using Bagger.Core.Excavators;
using Bagger.Core.Input;
using Bagger.Core.Simulation;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// The <see cref="SystemPhase.Input"/> system: turns the step's device-neutral actions into <see cref="World.Controls"/>.
/// Its input applies to the next tick only.
/// </summary>
internal sealed class PlayerInputSystem : IGameSystem
{
    private ControlInput _controls;

    public SystemPhase Phase => SystemPhase.Input;

    /// <summary>Uses these controls in the next tick.</summary>
    public void SetControls(in ControlInput controls) => _controls = controls;

    public void Update(World world, GameTime time)
    {
        world.Controls = _controls;
        _controls = ControlInput.None;
    }
}

/// <summary>
/// The <see cref="SystemPhase.Machine"/> system: changes the scene's tool on request, then moves the excavator over the
/// soil and
/// raises <see cref="JointLimitReached"/> for every joint that came to rest against a limit this tick.
/// </summary>
internal sealed class MachineSystem(GameScene scene) : IGameSystem
{
    private static readonly JointKind[] JointKinds = [JointKind.Swing, JointKind.Boom, JointKind.Stick, JointKind.Tool];

    public SystemPhase Phase => SystemPhase.Machine;

    public void Update(World world, GameTime time)
    {
        var controls = world.Controls;
        if (controls.ChangeTool)
        {
            scene.TryCycleTool();
        }

        var excavator = scene.Excavator;
        var before = excavator.Joints;
        excavator.Update(controls, (float)time.StepSeconds, GameScene.PlayArea, scene.Soil);
        var after = excavator.Joints;
        foreach (var kind in JointKinds)
        {
            var joint = excavator.Definition.GetJoint(kind);
            if (joint.IsLimited && after[kind] != before[kind] && (after[kind] == joint.MinAngle || after[kind] == joint.MaxAngle))
            {
                world.Events.Publish(new JointLimitReached(scene.MachineId, kind, after[kind] == joint.MaxAngle));
            }
        }
    }
}

/// <summary>
/// The first <see cref="SystemPhase.Soil"/> system: the excavator's tool cuts, carries and dumps soil (see
/// <see cref="Excavator.Dig"/>) after the machine moved it.
/// </summary>
internal sealed class DiggingSystem(GameScene scene) : IGameSystem
{
    public SystemPhase Phase => SystemPhase.Soil;

    public void Update(World world, GameTime time) => scene.Excavator.Dig(scene.Soil, (float)time.StepSeconds);
}

/// <summary>
/// The <see cref="SystemPhase.Soil"/> system after digging: lets edited soil slump, at most
/// <see cref="GameScene.SettleBudget"/> units of work per tick.
/// </summary>
internal sealed class SettlingSystem(GameScene scene) : IGameSystem
{
    public SystemPhase Phase => SystemPhase.Soil;

    public void Update(World world, GameTime time) => scene.Soil.Settle(GameScene.SettleBudget);
}

/// <summary>
/// The <see cref="SystemPhase.Presentation"/> system: switches the camera view on request and lets the camera follow
/// the excavator's settled pose.
/// </summary>
internal sealed class CameraSystem(GameScene scene) : IGameSystem
{
    public SystemPhase Phase => SystemPhase.Presentation;

    public void Update(World world, GameTime time)
    {
        if (world.Controls.ToggleCamera)
        {
            scene.CameraRig.ToggleMode(scene.Excavator);
        }

        scene.CameraRig.Update(scene.Excavator, (float)time.StepSeconds);
    }
}

/// <summary>
/// The <see cref="SystemPhase.Presentation"/> system after the camera: steps the scene's <see cref="Audio.MachineAudio"/>
/// with the tick's controls and the excavator as it moved (engine load, hydraulics, travel, relief).
/// </summary>
internal sealed class MachineAudioSystem(GameScene scene) : IGameSystem
{
    public SystemPhase Phase => SystemPhase.Presentation;

    public void Update(World world, GameTime time) => scene.MachineAudio.Step(scene.Excavator, world.Controls, (float)time.StepSeconds);
}
