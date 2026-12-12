using Bagger.Core.Excavators;
using Bagger.Core.Input;

namespace Bagger.Core.Audio;

/// <summary>
/// What the excavator sounds like, frame by frame: the diesel engine, the hydraulics whine, the strained relief tone,
/// the tracks or tyres, and a clunk when the tool changes (clips in <see cref="MachineSounds"/>, tuning in the
/// components: <see cref="EngineSound"/>, <see cref="HydraulicsSound"/>, <see cref="TravelSound"/>).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Step"/> runs once per simulation tick (from a world system), so the engine load rises and falls at the same
/// rate at any frame rate; <see cref="AddVoices"/> runs once per frame and interpolates between the last two ticks with
/// the loop's alpha, like rendering would. Audio is output only: nothing here feeds back into the simulation.
/// </para>
/// <para>
/// The relief tone plays while a joint rests against a limit (announced by <see cref="Simulation.JointLimitReached"/>, see
/// <see cref="OnJointLimitReached"/>) and its axis still pushes towards that limit.
/// </para>
/// </remarks>
public sealed class MachineAudio
{
    /// <summary>Voice id of the engine.</summary>
    public const string EngineVoice = "engine";

    /// <summary>Voice id of the hydraulics whine.</summary>
    public const string HydraulicsVoice = "hydraulics";

    /// <summary>Voice id of the relief tone.</summary>
    public const string ReliefVoice = "relief";

    /// <summary>Voice id of a tracked undercarriage traveling.</summary>
    public const string TracksVoice = "tracks";

    /// <summary>Voice id of a wheeled undercarriage traveling.</summary>
    public const string TyresVoice = "tyres";

    private static readonly JointKind[] JointKinds = [JointKind.Swing, JointKind.Boom, JointKind.Stick, JointKind.Tool];

    // Per joint: +1 while it rests at its maximum, −1 at its minimum, 0 elsewhere.
    private readonly int[] _limits = new int[JointKinds.Length];
    private float _load;
    private float _previousLoad;
    private float _hydraulics;
    private float _previousHydraulics;
    private float _travel;
    private float _previousTravel;
    private bool _clunkPending;

    /// <summary>What the controls ask of the engine in [0, 1]: the sum of the absolute drive and joint axes, clamped.</summary>
    public float Demand { get; private set; }

    /// <summary>The engine load in [0, 1] after the last tick (0 = idle, 1 = full); it follows <see cref="Demand"/> at a limited rate.</summary>
    public float EngineLoad => _load;

    /// <summary>How hard the hydraulics work in [0, 1]: the total joint speed relative to <see cref="HydraulicsSound.FullJointSpeed"/>.</summary>
    public float HydraulicsLevel => _hydraulics;

    /// <summary>How fast the machine travels in [0, 1]: its absolute speed relative to <see cref="TravelSound.FullSpeed"/>.</summary>
    public float TravelLevel => _travel;

    /// <summary>Whether a joint is held against a limit, so the relief tone plays.</summary>
    public bool IsRelieving { get; private set; }

    /// <summary>The engine demand of <paramref name="controls"/>: the sum of the absolute values of every axis, clamped to [0, 1].</summary>
    public static float DemandOf(in ControlInput controls) => Math.Clamp(
        MathF.Abs(controls.Drive) + MathF.Abs(controls.Turn) + MathF.Abs(controls.Swing)
        + MathF.Abs(controls.Boom) + MathF.Abs(controls.Stick) + MathF.Abs(controls.Tool),
        0f,
        1f);

    /// <summary>
    /// Advances one tick of <paramref name="dt"/> seconds after <paramref name="excavator"/> moved under
    /// <paramref name="controls"/>: the engine load moves towards the demand at the tuned rise or fall rate, the hydraulics
    /// and travel levels follow the joint and drive speeds, and the relief tone starts or stops.
    /// </summary>
    public void Step(Excavator excavator, in ControlInput controls, float dt)
    {
        ArgumentNullException.ThrowIfNull(excavator);
        var definition = excavator.Definition;
        var engine = definition.UpperStructure.EngineSound;
        var hydraulics = definition.UpperStructure.HydraulicsSound;
        _previousLoad = _load;
        _previousHydraulics = _hydraulics;
        _previousTravel = _travel;

        Demand = DemandOf(controls);
        var rate = Demand > _load ? engine.RiseRate : engine.FallRate;
        _load = ExcavatorMotion.Approach(_load, Demand, rate * dt);

        var speeds = excavator.JointSpeeds;
        var jointSpeed = MathF.Abs(speeds.Swing) + MathF.Abs(speeds.Boom) + MathF.Abs(speeds.Stick) + MathF.Abs(speeds.Tool);
        _hydraulics = Math.Clamp(jointSpeed / hydraulics.FullJointSpeed, 0f, 1f);
        _travel = Math.Clamp(MathF.Abs(excavator.Drive.Speed) / definition.Undercarriage.TravelSound.FullSpeed, 0f, 1f);

        IsRelieving = false;
        for (var i = 0; i < JointKinds.Length; i++)
        {
            if (_limits[i] == 0)
            {
                continue;
            }

            var kind = JointKinds[i];
            var joint = definition.GetJoint(kind);
            var limit = _limits[i] > 0 ? joint.MaxAngle : joint.MinAngle;
            if (excavator.Joints[kind] != limit)
            {
                _limits[i] = 0; // moved away from the limit
            }
            else if (MathF.Sign(controls[kind]) == _limits[i])
            {
                IsRelieving = true;
            }
        }
    }

    /// <summary>Joint <paramref name="joint"/> of the current machine came to rest against its maximum or minimum.</summary>
    public void OnJointLimitReached(JointKind joint, bool isMaximum) => _limits[Array.IndexOf(JointKinds, joint)] = isMaximum ? 1 : -1;

    /// <summary>The current machine's tool was changed: the next <see cref="AddVoices"/> plays the clunk.</summary>
    public void OnToolChanged() => _clunkPending = true;

    /// <summary>A new machine was spawned: idle engine, silent hydraulics and travel, no joint at a limit.</summary>
    public void Reset()
    {
        _load = _previousLoad = 0;
        _hydraulics = _previousHydraulics = 0;
        _travel = _previousTravel = 0;
        Demand = 0;
        IsRelieving = false;
        Array.Clear(_limits);
        _clunkPending = false;
    }

    /// <summary>
    /// Adds this frame's voices of <paramref name="excavator"/> to <paramref name="player"/>, interpolated between the last
    /// two ticks by <paramref name="alpha"/>: the engine (always), and the hydraulics, relief and travel voices while they
    /// are audible (a travel sound with <see cref="TravelSound.Gain"/> 0 is muted), plus the clunk of a tool change. While <paramref name="paused"/>, only the engine plays, idling quietly
    /// (<see cref="EngineSound.PausedGain"/>), and a pending clunk is dropped.
    /// </summary>
    public void AddVoices(SoundPlayer player, Excavator excavator, double alpha, bool paused)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(excavator);
        var definition = excavator.Definition;
        var engine = definition.UpperStructure.EngineSound;
        var clunk = _clunkPending;
        _clunkPending = false;
        if (paused)
        {
            player.PlayLoop(EngineVoice, MachineSounds.EngineClipId, engine.PausedGain, engine.IdlePitch);
            return;
        }

        var t = (float)Math.Clamp(alpha, 0, 1);
        var load = Lerp(_previousLoad, _load, t);
        player.PlayLoop(EngineVoice, MachineSounds.EngineClipId, Lerp(engine.IdleGain, engine.FullGain, load), Lerp(engine.IdlePitch, engine.FullPitch, load));

        var hydraulics = definition.UpperStructure.HydraulicsSound;
        var level = Lerp(_previousHydraulics, _hydraulics, t);
        if (level > 0)
        {
            player.PlayLoop(HydraulicsVoice, MachineSounds.HydraulicsClipId, hydraulics.Gain * level, Lerp(hydraulics.MinPitch, hydraulics.MaxPitch, level));
        }

        if (IsRelieving)
        {
            player.PlayLoop(ReliefVoice, MachineSounds.ReliefClipId, hydraulics.ReliefGain, hydraulics.ReliefPitch);
        }

        var travel = definition.Undercarriage.TravelSound;
        var speed = Lerp(_previousTravel, _travel, t);
        if (speed > 0 && travel.Gain > 0)
        {
            var clip = MachineSounds.TravelClipFor(definition.Undercarriage);
            var voice = clip == MachineSounds.TracksClipId ? TracksVoice : TyresVoice;
            player.PlayLoop(voice, clip, travel.Gain * speed, Lerp(travel.MinPitch, travel.MaxPitch, speed));
        }

        if (clunk)
        {
            player.PlayOneShot(MachineSounds.ToolClunkClipId);
        }
    }

    private static float Lerp(float from, float to, float t) => from + ((to - from) * t);
}
