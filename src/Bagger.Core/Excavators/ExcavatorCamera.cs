using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Excavators;

/// <summary>How the player looks at the excavator.</summary>
public enum CameraMode
{
    /// <summary>Behind and above the house, following it smoothly (the default).</summary>
    Chase,

    /// <summary>The operator's view from the cab seat.</summary>
    Cab,
}

/// <summary>
/// The camera that follows an excavator. The chase view trails behind and above the house: it turns with the
/// heading and the swing and aims between the house and the tool, so both stay in view. Its state eases
/// toward the excavator once per simulation step (deterministic, frame-rate independent). The cab view is fixed to
/// the operator's seat. The chase state keeps following while the cab view is active, so switching back is smooth.
/// </summary>
public sealed class ExcavatorCamera
{
    /// <summary>Horizontal distance of the chase camera behind its focus, in meters.</summary>
    public const float ChaseDistance = 10.5f;

    /// <summary>
    /// Sideways offset of the chase camera toward the cab (left) side, in meters: a slightly oblique view shows the
    /// tool beside the boom instead of hiding it behind.
    /// </summary>
    public const float ChaseSide = 4f;

    /// <summary>Height of the chase camera above its focus, in meters.</summary>
    public const float ChaseHeight = 6f;

    /// <summary>Height of the chase focus above the slewing ring, in meters.</summary>
    public const float FocusHeight = 1.2f;

    /// <summary>
    /// Where the chase camera aims between the focus (0) and the tool tip (1): far enough toward the tool to keep it
    /// in view at full reach, close enough to keep the house in view with the arm raised.
    /// </summary>
    public const float ToolWeight = 0.3f;

    /// <summary>Time constant of the chase camera's easing, in seconds: it closes about 63 % of a gap in this time.</summary>
    public const float ChaseLag = 0.25f;

    /// <summary>Where the operator looks, in the house frame relative to the eye: ahead and a little down.</summary>
    public static readonly Vector3 CabLookDirection = new(10f, -2.5f, 0f);

    private const float Degrees = MathF.PI / 180f;
    private const float ChaseFieldOfView = 55 * Degrees;
    private const float CabFieldOfView = 70 * Degrees;

    private float _yaw;
    private Vector3 _focus;
    private Vector3 _lookAt;

    /// <summary>Creates a chase camera already in place behind <paramref name="excavator"/>.</summary>
    public ExcavatorCamera(Excavator excavator)
    {
        Snap(excavator);
    }

    /// <summary>The active view.</summary>
    public CameraMode Mode { get; private set; }

    /// <summary>The camera for the active view, as of the last <see cref="Update"/>, <see cref="Snap"/> or toggle.</summary>
    public Camera Camera { get; private set; } = null!;

    /// <summary>Switches between <see cref="CameraMode.Chase"/> and <see cref="CameraMode.Cab"/>.</summary>
    public void ToggleMode(Excavator excavator)
    {
        Mode = Mode == CameraMode.Chase ? CameraMode.Cab : CameraMode.Chase;
        Camera = Compose(excavator);
    }

    /// <summary>Jumps straight to the resting place behind <paramref name="excavator"/> (e.g. after a respawn).</summary>
    public void Snap(Excavator excavator)
    {
        ArgumentNullException.ThrowIfNull(excavator);
        _yaw = HouseYaw(excavator);
        _focus = Focus(excavator);
        _lookAt = LookAt(excavator, _focus);
        Camera = Compose(excavator);
    }

    /// <summary>Eases the chase state toward <paramref name="excavator"/> over <paramref name="dt"/> seconds.</summary>
    public void Update(Excavator excavator, float dt)
    {
        ArgumentNullException.ThrowIfNull(excavator);
        var follow = 1 - MathF.Exp(-dt / ChaseLag);
        _yaw = JointDefinition.Wrap(_yaw + (JointDefinition.Wrap(HouseYaw(excavator) - _yaw) * follow));
        var focus = Focus(excavator);
        _focus = Vector3.Lerp(_focus, focus, follow);
        _lookAt = Vector3.Lerp(_lookAt, LookAt(excavator, focus), follow);
        Camera = Compose(excavator);
    }

    // The house turns with the heading and the swing.
    private static float HouseYaw(Excavator excavator) => excavator.Pose.Heading + excavator.Joints.Swing;

    private static Vector3 Focus(Excavator excavator) =>
        Vector3.Transform(new Vector3(0, FocusHeight, 0), excavator.Transforms[ComponentKind.UpperStructure]);

    // Between the house and the tool tip, so both stay in the picture wherever the arm reaches.
    private static Vector3 LookAt(Excavator excavator, Vector3 focus) => Vector3.Lerp(focus, excavator.ToolTip, ToolWeight);

    private Camera Compose(Excavator excavator)
    {
        if (Mode == CameraMode.Cab)
        {
            var house = excavator.Transforms[ComponentKind.UpperStructure];
            var eye = excavator.Definition.UpperStructure.OperatorEye;
            return new Camera(Vector3.Transform(eye, house), Vector3.Transform(eye + CabLookDirection, house), CabFieldOfView, 0.05f, 200f);
        }

        var position = _focus
            - (ExcavatorMotion.Forward(_yaw) * ChaseDistance)
            + (ExcavatorMotion.Forward(_yaw + (MathF.PI / 2)) * ChaseSide)
            + new Vector3(0, ChaseHeight, 0);
        return new Camera(position, _lookAt, ChaseFieldOfView, 0.1f, 200f);
    }
}
