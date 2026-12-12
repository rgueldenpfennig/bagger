namespace Bagger.Core.Excavators;

/// <summary>
/// How the diesel engine of an <see cref="UpperStructure"/> sounds. Its pitch (playback rate) and gain follow the engine
/// load (see <see cref="Audio.MachineAudio"/>): 0 at idle, 1 at full. The load moves towards the demand of the controls
/// at a limited rate, so the engine is heard revving up and down instead of jumping.
/// </summary>
/// <param name="IdlePitch">Playback rate at idle (load 0); 1 plays the clip as synthesized.</param>
/// <param name="FullPitch">Playback rate at full load.</param>
/// <param name="IdleGain">Linear gain at idle.</param>
/// <param name="FullGain">Linear gain at full load.</param>
/// <param name="RiseRate">How fast the load rises, per second (2 = from idle to full in half a second).</param>
/// <param name="FallRate">How fast the load falls, per second.</param>
/// <param name="PausedGain">Linear gain of the idling engine while the game is paused.</param>
public sealed record EngineSound(
    float IdlePitch,
    float FullPitch,
    float IdleGain,
    float FullGain,
    float RiseRate,
    float FallRate,
    float PausedGain);

/// <summary>
/// How the hydraulics of an <see cref="UpperStructure"/> sound: a whine that follows the total speed of the joints
/// (swing, boom, stick, tool), and the strained "over relief" tone while a cylinder is held against the end of its stroke.
/// </summary>
/// <param name="FullJointSpeed">Total joint speed in rad/s (sum of their absolute speeds) at which the whine is loudest.</param>
/// <param name="Gain">Linear gain of the whine at <paramref name="FullJointSpeed"/> and above; it is silent at rest.</param>
/// <param name="MinPitch">Playback rate of the whine when the joints barely move.</param>
/// <param name="MaxPitch">Playback rate of the whine at <paramref name="FullJointSpeed"/>.</param>
/// <param name="ReliefGain">Linear gain of the relief tone.</param>
/// <param name="ReliefPitch">Playback rate of the relief tone.</param>
public sealed record HydraulicsSound(
    float FullJointSpeed,
    float Gain,
    float MinPitch,
    float MaxPitch,
    float ReliefGain,
    float ReliefPitch);

/// <summary>
/// How an <see cref="Undercarriage"/> sounds while it travels: tracks clatter, tyres roll (the clip follows the
/// undercarriage's type). Gain and pitch follow the absolute travel speed; standing still is silent.
/// </summary>
/// <param name="FullSpeed">Travel speed in m/s at which the sound is loudest and highest.</param>
/// <param name="Gain">Linear gain at <paramref name="FullSpeed"/> and above; 0 mutes the travel sound (no voice plays).</param>
/// <param name="MinPitch">Playback rate when barely moving.</param>
/// <param name="MaxPitch">Playback rate at <paramref name="FullSpeed"/>.</param>
public sealed record TravelSound(float FullSpeed, float Gain, float MinPitch, float MaxPitch);
