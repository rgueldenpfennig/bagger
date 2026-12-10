using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>The slots of an excavator assembly, from the ground up.</summary>
public enum ComponentKind
{
    /// <summary>Tracks or wheeled chassis; carries the slewing ring.</summary>
    Undercarriage,

    /// <summary>House with cab, engine and counterweight; turns on the slewing ring.</summary>
    UpperStructure,

    /// <summary>Main lifting arm, pinned to the house.</summary>
    Boom,

    /// <summary>Second arm segment (arm, dipper) with the quick coupler at its end.</summary>
    Stick,

    /// <summary>The working tool on the quick coupler, e.g. a bucket.</summary>
    Tool,
}

/// <summary>
/// A real-world excavator component as data: its size and the frames where the next component attaches.
/// Local frames: X forward, Y up, Z to the right, 1 unit = 1 m. Meshes are built elsewhere
/// (<see cref="ExcavatorMeshes"/>), so new variants are mostly new parameter sets.
/// </summary>
public interface IExcavatorComponent
{
    /// <summary>Stable identifier, unique within its <see cref="Kind"/> (used in the catalog and snapshots).</summary>
    string Id { get; }

    /// <summary>Translation key of the display name.</summary>
    string NameKey { get; }

    /// <summary>The slot this component fills.</summary>
    ComponentKind Kind { get; }

    /// <summary>Declared dimensions: the box in the local frame that contains the whole component.</summary>
    BoundingBox Bounds { get; }

    /// <summary>Named frames where the next component (or a tool's working point) attaches.</summary>
    IReadOnlyList<MountPoint> MountPoints { get; }
}

/// <summary>Locomotion base: <see cref="TrackedUndercarriage"/> or <see cref="WheeledUndercarriage"/>.</summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="SlewingRingHeight">Height of the slewing ring's top above the ground (local origin) in meters.</param>
/// <param name="SwingMotion">How fast the slewing ring turns the house.</param>
public abstract record Undercarriage(string Id, string NameKey, float SlewingRingHeight, JointMotion SwingMotion) : IExcavatorComponent
{
    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.Undercarriage;

    /// <inheritdoc />
    public abstract BoundingBox Bounds { get; }

    /// <summary>Where the upper structure sits; the swing joint turns it endlessly about +Y.</summary>
    public MountPoint SlewingRing => new(
        MountPointNames.SlewingRing,
        new Vector3(0, SlewingRingHeight, 0),
        JointDefinition.Unlimited(JointKind.Swing, Vector3.UnitY, motion: SwingMotion));

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [SlewingRing];

    /// <summary>How it sounds while traveling (tuning next to the drive's).</summary>
    public required TravelSound TravelSound { get; init; }
}

/// <summary>
/// Crawler tracks (track frames with sprocket, idler and rollers, plus shoes) joined by the car body.
/// Tracks give stability and spin-on-the-spot turns.
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Length">Overall track length in meters.</param>
/// <param name="TrackGauge">Distance between the track centers in meters.</param>
/// <param name="ShoeWidth">Width of the track shoes in meters.</param>
/// <param name="TrackHeight">Height of the tracks in meters.</param>
/// <param name="SlewingRingHeight">Height of the slewing ring's top in meters.</param>
/// <param name="SwingMotion">How fast the slewing ring turns the house.</param>
/// <param name="Drive">Skid-steering drive: speeds and turn rate.</param>
public sealed record TrackedUndercarriage(
    string Id,
    string NameKey,
    float Length,
    float TrackGauge,
    float ShoeWidth,
    float TrackHeight,
    float SlewingRingHeight,
    JointMotion SwingMotion,
    TrackDrive Drive) : Undercarriage(Id, NameKey, SlewingRingHeight, SwingMotion)
{
    /// <summary>Overall width from the outer edge of one track to the other.</summary>
    public float OverallWidth => TrackGauge + ShoeWidth;

    /// <inheritdoc />
    public override BoundingBox Bounds => new(
        new Vector3(-Length / 2, 0, -OverallWidth / 2),
        new Vector3(Length / 2, SlewingRingHeight, OverallWidth / 2));
}

/// <summary>Wheeled chassis with two axles and four wheels: faster on roads, less stable than tracks.</summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Wheelbase">Distance between the axles in meters.</param>
/// <param name="AxleTrack">Distance between the left and right wheel centers in meters.</param>
/// <param name="WheelRadius">Tire radius in meters.</param>
/// <param name="WheelWidth">Tire width in meters.</param>
/// <param name="ChassisLength">Length of the chassis frame in meters.</param>
/// <param name="SlewingRingHeight">Height of the slewing ring's top in meters.</param>
/// <param name="SwingMotion">How fast the slewing ring turns the house.</param>
/// <param name="Drive">Car-like drive: speeds and steering.</param>
public sealed record WheeledUndercarriage(
    string Id,
    string NameKey,
    float Wheelbase,
    float AxleTrack,
    float WheelRadius,
    float WheelWidth,
    float ChassisLength,
    float SlewingRingHeight,
    JointMotion SwingMotion,
    WheelDrive Drive) : Undercarriage(Id, NameKey, SlewingRingHeight, SwingMotion)
{
    /// <summary>Number of wheels (two axles).</summary>
    public const int WheelCount = 4;

    /// <summary>Overall width across the outer tire faces.</summary>
    public float OverallWidth => AxleTrack + WheelWidth;

    /// <inheritdoc />
    public override BoundingBox Bounds
    {
        get
        {
            var halfLength = MathF.Max(ChassisLength / 2, (Wheelbase / 2) + WheelRadius);
            return new(new Vector3(-halfLength, 0, -OverallWidth / 2), new Vector3(halfLength, SlewingRingHeight, OverallWidth / 2));
        }
    }

    /// <summary>Wheel centers in the local frame: front left, front right, rear left, rear right.</summary>
    public IReadOnlyList<Vector3> WheelCenters =>
    [
        new(Wheelbase / 2, WheelRadius, -AxleTrack / 2),
        new(Wheelbase / 2, WheelRadius, AxleTrack / 2),
        new(-Wheelbase / 2, WheelRadius, -AxleTrack / 2),
        new(-Wheelbase / 2, WheelRadius, AxleTrack / 2),
    ];
}

/// <summary>
/// The house: deck, cab (left front), engine compartment and rear counterweight. Its origin is the slewing
/// ring's top center; it carries the boom foot pin and the base pins of the boom cylinders.
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Width">Width in meters.</param>
/// <param name="FrontLength">Distance from the swing axis to the front edge in meters.</param>
/// <param name="TailRadius">Distance from the swing axis to the back of the counterweight in meters.</param>
/// <param name="DeckHeight">Thickness of the main frame (deck) in meters.</param>
/// <param name="EngineHoodHeight">Height of the engine compartment above the deck in meters.</param>
/// <param name="CounterweightLength">Length of the counterweight in meters.</param>
/// <param name="CabLength">Cab length in meters.</param>
/// <param name="CabWidth">Cab width in meters (the cab sits on the left edge).</param>
/// <param name="CabHeight">Cab height above the deck in meters.</param>
/// <param name="BoomPin">Boom foot pin position; the boom joint is declared here.</param>
/// <param name="BoomJoint">Boom joint (pitch about +Z).</param>
/// <param name="BoomCylinderBase">Base pin of the right boom cylinder; the left one mirrors Z.</param>
public sealed record UpperStructure(
    string Id,
    string NameKey,
    float Width,
    float FrontLength,
    float TailRadius,
    float DeckHeight,
    float EngineHoodHeight,
    float CounterweightLength,
    float CabLength,
    float CabWidth,
    float CabHeight,
    Vector3 BoomPin,
    JointDefinition BoomJoint,
    Vector3 BoomCylinderBase) : IExcavatorComponent
{
    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.UpperStructure;

    /// <inheritdoc />
    public BoundingBox Bounds => new(
        new Vector3(-TailRadius, 0, -Width / 2),
        new Vector3(FrontLength, DeckHeight + CabHeight, Width / 2));

    /// <summary>The operator's eyes, seated in the cab, in the house frame (used by the cab camera).</summary>
    public Vector3 OperatorEye => new(FrontLength - (CabLength * 0.45f), DeckHeight + (CabHeight * 0.75f), (-Width / 2) + (CabWidth / 2));

    /// <summary>Where the boom attaches.</summary>
    public MountPoint BoomMount => new(MountPointNames.BoomPin, BoomPin, BoomJoint);

    /// <summary>How the engine in the house sounds.</summary>
    public required EngineSound EngineSound { get; init; }

    /// <summary>How the hydraulics (driven by the engine's pumps) sound.</summary>
    public required HydraulicsSound HydraulicsSound { get; init; }

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [BoomMount];
}

/// <summary>
/// Dimensions of a hydraulic cylinder: its pin-to-pin length when fully retracted and fully extended.
/// </summary>
/// <param name="RetractedLength">Shortest pin-to-pin length in meters.</param>
/// <param name="ExtendedLength">Longest pin-to-pin length in meters.</param>
/// <param name="BarrelRadius">Outer radius of the barrel in meters.</param>
/// <param name="RodRadius">Radius of the piston rod in meters.</param>
public sealed record CylinderSpec(float RetractedLength, float ExtendedLength, float BarrelRadius, float RodRadius)
{
    /// <summary>Stroke: how far the rod travels.</summary>
    public float Stroke => ExtendedLength - RetractedLength;
}

/// <summary>
/// The main lifting arm, banana-shaped. Its origin is the foot pin and its chord runs along +X to the
/// stick pin. It carries the rod pins of the boom cylinders and the base pin of the stick cylinder.
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Length">Pin-to-pin length (foot pin to stick pin) in meters.</param>
/// <param name="Knee">The bend of the boom above the chord, in the XY plane of the local frame.</param>
/// <param name="Width">Width in meters.</param>
/// <param name="FootHeight">Section height at the foot in meters.</param>
/// <param name="KneeHeight">Section height at the knee in meters.</param>
/// <param name="TipHeight">Section height at the stick pin in meters.</param>
/// <param name="StickJoint">Stick joint (pitch about +Z), declared at the stick pin.</param>
/// <param name="BoomCylinderRodPin">Rod pin of the right boom cylinder; the left one mirrors Z.</param>
/// <param name="BoomCylinder">Size of each boom cylinder.</param>
/// <param name="StickCylinderBase">Base pin of the stick cylinder (on top of the boom).</param>
/// <param name="StickCylinder">Size of the stick cylinder.</param>
public sealed record Boom(
    string Id,
    string NameKey,
    float Length,
    Vector2 Knee,
    float Width,
    float FootHeight,
    float KneeHeight,
    float TipHeight,
    JointDefinition StickJoint,
    Vector3 BoomCylinderRodPin,
    CylinderSpec BoomCylinder,
    Vector3 StickCylinderBase,
    CylinderSpec StickCylinder) : IExcavatorComponent
{
    /// <summary>Size of the lugs that hold a cylinder pin, in meters.</summary>
    public const float LugSize = 0.12f;

    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.Boom;

    /// <inheritdoc />
    public BoundingBox Bounds => new(
        new Vector3(-FootHeight / 2, MathF.Min(-MathF.Max(FootHeight, TipHeight) / 2, BoomCylinderRodPin.Y - LugSize), -MathF.Max(Width / 2, MathF.Abs(BoomCylinderRodPin.Z) + (LugSize / 2))),
        new Vector3(Length + (TipHeight / 2), MathF.Max(Knee.Y + (KneeHeight / 2), StickCylinderBase.Y + LugSize), MathF.Max(Width / 2, MathF.Abs(BoomCylinderRodPin.Z) + (LugSize / 2))));

    /// <summary>Where the stick attaches.</summary>
    public MountPoint StickMount => new(MountPointNames.StickPin, new Vector3(Length, 0, 0), StickJoint);

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [StickMount];
}

/// <summary>
/// The stick (arm, dipper). Its origin is the boom–stick pin and it runs along +X to the quick-coupler pin.
/// A lever behind the pin carries the stick cylinder's rod pin. The stick also carries the tool cylinder and
/// its linkage, whose rod pin turns with the tool (it is given in the tool joint's frame).
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="NameKey">Translation key of the display name.</param>
/// <param name="Length">Pin-to-pin length (stick pin to coupler pin) in meters.</param>
/// <param name="Width">Width in meters.</param>
/// <param name="RootHeight">Section height at the stick pin in meters.</param>
/// <param name="TipHeight">Section height at the coupler in meters.</param>
/// <param name="StickCylinderRodPin">Rod pin of the stick cylinder on the lever behind the pin.</param>
/// <param name="ToolCylinderBase">Base pin of the tool cylinder (on top of the stick).</param>
/// <param name="ToolLinkPin">Rod pin of the tool cylinder on the coupler linkage, in the tool joint's frame.</param>
/// <param name="ToolCylinder">Size of the tool cylinder.</param>
/// <param name="ToolJoint">Tool joint (pitch about +Z), declared at the coupler.</param>
/// <param name="CouplerClass">Quick-coupler interface; a tool fits only if its class matches.</param>
public sealed record Stick(
    string Id,
    string NameKey,
    float Length,
    float Width,
    float RootHeight,
    float TipHeight,
    Vector3 StickCylinderRodPin,
    Vector3 ToolCylinderBase,
    Vector3 ToolLinkPin,
    CylinderSpec ToolCylinder,
    JointDefinition ToolJoint,
    string CouplerClass) : IExcavatorComponent
{
    /// <summary>Size of the lugs and linkage plates that hold a cylinder pin, in meters.</summary>
    public const float LugSize = 0.12f;

    /// <inheritdoc />
    public ComponentKind Kind => ComponentKind.Stick;

    /// <inheritdoc />
    public BoundingBox Bounds => new(
        new Vector3(MathF.Min(-RootHeight / 2, StickCylinderRodPin.X - LugSize), -RootHeight / 2, -Width / 2),
        new Vector3(Length + (TipHeight / 2), MathF.Max(RootHeight / 2, MathF.Max(StickCylinderRodPin.Y, ToolCylinderBase.Y) + LugSize), Width / 2));

    /// <summary>
    /// Dimensions of the quick coupler and its linkage, in the tool joint's frame (they turn with the tool).
    /// </summary>
    public BoundingBox CouplerBounds => new BoundingBox(
        new Vector3(-0.2f, -0.05f, -Width / 2),
        new Vector3(0.45f, 0.3f, Width / 2)).Union(new BoundingBox(
            new Vector3(MathF.Min(0, ToolLinkPin.X) - LugSize, MathF.Min(0, ToolLinkPin.Y) - LugSize, -Width / 2),
            new Vector3(MathF.Max(0, ToolLinkPin.X) + LugSize, MathF.Max(0, ToolLinkPin.Y) + LugSize, Width / 2)));

    /// <summary>Where the tool attaches.</summary>
    public MountPoint CouplerMount => new(MountPointNames.Coupler, new Vector3(Length, 0, 0), ToolJoint);

    /// <inheritdoc />
    public IReadOnlyList<MountPoint> MountPoints => [CouplerMount];
}
