using System.Numerics;
using Bagger.Core.Localization;

namespace Bagger.Core.Excavators;

/// <summary>
/// The built-in components, approximating a 15–20 t class excavator (1 unit = 1 m). Joint ranges and
/// cylinder strokes are chosen together: every cylinder stays between its retracted and extended length
/// over its joint's whole range.
/// </summary>
/// <remarks>
/// The joints' digging forces (<see cref="JointMotion.MaxForce"/>) are those of a Komatsu PC170LC-11 (17.5–18.7 t,
/// 2.61 m arm) in its brochure, ISO 6015 rating without Power Max: bucket digging force 113 kN (the tool) and arm
/// crowd force 80.4 kN (the stick). Spec sheets give no boom force; the boom's cylinders are the strongest of the
/// three, so it gets the bucket digging force.
/// </remarks>
public static class BuiltInParts
{
    /// <summary>Coupler class of the built-in stick and tools.</summary>
    public const string CouplerClass = "20t";

    /// <summary>The tool's (and the boom's) digging force at the cutting edge in N (see the remarks).</summary>
    public const float BucketDiggingForce = 113_000f;

    /// <summary>The stick's digging force at the cutting edge in N (see the remarks).</summary>
    public const float StickDiggingForce = 80_400f;

    private const float Degrees = MathF.PI / 180f;

    // The slewing ring of both undercarriages: 45°/s, reached in a third of a second.
    private static readonly JointMotion Swing = new(45 * Degrees, 135 * Degrees);

    /// <summary>Crawler tracks: 3.9 m long, 2.5 m track gauge, 0.6 m shoes.</summary>
    public static TrackedUndercarriage Tracked { get; } = new(
        Id: "tracked",
        NameKey: TextKeys.PartTracked,
        Length: 3.9f,
        TrackGauge: 2.5f,
        ShoeWidth: 0.6f,
        TrackHeight: 0.85f,
        SlewingRingHeight: 0.95f,
        SwingMotion: Swing,
        Drive: new TrackDrive(MaxSpeed: 3f, Acceleration: 2.5f, Braking: 4f, MaxTurnRate: 45 * Degrees, TurnAcceleration: 120 * Degrees));

    /// <summary>Wheeled chassis: 2.6 m wheelbase, four wheels.</summary>
    public static WheeledUndercarriage Wheeled { get; } = new(
        Id: "wheeled",
        NameKey: TextKeys.PartWheeled,
        Wheelbase: 2.6f,
        AxleTrack: 2.0f,
        WheelRadius: 0.55f,
        WheelWidth: 0.5f,
        ChassisLength: 3.6f,
        SlewingRingHeight: 1.3f,
        SwingMotion: Swing,
        Drive: new WheelDrive(MaxSpeed: 8f, Acceleration: 3f, Braking: 4f, MaxSteeringAngle: 35 * Degrees, SteeringRate: 70 * Degrees));

    /// <summary>House with the cab on the left front and the counterweight at the rear.</summary>
    public static UpperStructure House { get; } = new(
        Id: "house",
        NameKey: TextKeys.PartUpperStructure,
        Width: 2.5f,
        FrontLength: 1.25f,
        TailRadius: 2.75f,
        DeckHeight: 0.3f,
        EngineHoodHeight: 0.95f,
        CounterweightLength: 0.75f,
        CabLength: 1.65f,
        CabWidth: 0.8f,
        CabHeight: 1.65f,
        BoomPin: new Vector3(0.75f, 1.05f, 0),
        BoomJoint: JointDefinition.Limited(JointKind.Boom, Vector3.UnitZ, -45 * Degrees, 60 * Degrees, 20 * Degrees, new JointMotion(40 * Degrees, 250 * Degrees, BucketDiggingForce)),
        BoomCylinderBase: new Vector3(1.0f, 0.05f, 0.36f));

    /// <summary>Banana boom, 5.2 m pin to pin.</summary>
    public static Boom Boom { get; } = new(
        Id: "boom",
        NameKey: TextKeys.PartBoom,
        Length: 5.2f,
        Knee: new Vector2(2.3f, 0.75f),
        Width: 0.5f,
        FootHeight: 0.5f,
        KneeHeight: 0.7f,
        TipHeight: 0.45f,
        StickJoint: JointDefinition.Limited(JointKind.Stick, Vector3.UnitZ, -155 * Degrees, -35 * Degrees, -115 * Degrees, new JointMotion(45 * Degrees, 250 * Degrees, StickDiggingForce)),
        BoomCylinderRodPin: new Vector3(2.9f, 0.25f, 0.36f),
        BoomCylinder: new CylinderSpec(RetractedLength: 2.14f, ExtendedLength: 3.79f, BarrelRadius: 0.09f, RodRadius: 0.05f),
        StickCylinderBase: new Vector3(2.4f, 1.2f, 0),
        StickCylinder: new CylinderSpec(RetractedLength: 2.68f, ExtendedLength: 3.74f, BarrelRadius: 0.085f, RodRadius: 0.05f));

    /// <summary>Stick, 2.6 m pin to pin, with a quick coupler of class <see cref="CouplerClass"/>.</summary>
    public static Stick Stick { get; } = new(
        Id: "stick",
        NameKey: TextKeys.PartStick,
        Length: 2.6f,
        Width: 0.4f,
        RootHeight: 0.6f,
        TipHeight: 0.32f,
        StickCylinderRodPin: new Vector3(-0.5f, 0.45f, 0),
        ToolCylinderBase: new Vector3(0.3f, 0.5f, 0),
        ToolLinkPin: new Vector3(0.42f * MathF.Cos(130 * Degrees), 0.42f * MathF.Sin(130 * Degrees), 0),
        ToolCylinder: new CylinderSpec(RetractedLength: 1.91f, ExtendedLength: 2.8f, BarrelRadius: 0.075f, RodRadius: 0.045f),
        ToolJoint: JointDefinition.Limited(JointKind.Tool, Vector3.UnitZ, -140 * Degrees, 35 * Degrees, -75 * Degrees, new JointMotion(60 * Degrees, 350 * Degrees, BucketDiggingForce)),
        CouplerClass: CouplerClass);

    /// <summary>Digging bucket: 1.0 m wide, five teeth, 0.7 m³.</summary>
    public static Bucket Bucket { get; } = new(
        Id: "bucket",
        NameKey: TextKeys.PartBucket,
        Width: 1.0f,
        Capacity: 0.7f,
        Profile: new BucketProfile(TipRadius: 1.35f, ShellDepth: 0.5f, OpeningDrop: 0.3f),
        TeethCount: 5,
        CouplerClass: CouplerClass);

    /// <summary>Ditch-cleaning bucket: 1.8 m wide, no teeth, 0.9 m³.</summary>
    public static DitchBucket DitchBucket { get; } = new(
        Id: "ditch-bucket",
        NameKey: TextKeys.PartDitchBucket,
        Width: 1.8f,
        Capacity: 0.9f,
        Profile: new BucketProfile(TipRadius: 1.25f, ShellDepth: 0.38f, OpeningDrop: 0.22f),
        CouplerClass: CouplerClass);
}
