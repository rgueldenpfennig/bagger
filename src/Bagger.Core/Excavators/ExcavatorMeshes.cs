using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.Core.Excavators;

/// <summary>
/// Colors of the excavator's low-poly look, specified in sRGB (as they were picked on a display); the meshes carry
/// their <see cref="SrgbColor.Linear"/> values.
/// </summary>
public static class ExcavatorPalette
{
    /// <summary>Construction yellow: house, boom, stick and cylinder barrels.</summary>
    public static readonly SrgbColor Body = new(0.95f, 0.72f, 0.1f);

    /// <summary>Undercarriage, track frames and car body.</summary>
    public static readonly SrgbColor Undercarriage = new(0.24f, 0.24f, 0.26f);

    /// <summary>Track shoes.</summary>
    public static readonly SrgbColor Track = new(0.13f, 0.13f, 0.14f);

    /// <summary>Tires.</summary>
    public static readonly SrgbColor Tire = new(0.05f, 0.05f, 0.05f);

    /// <summary>Tools, hubs and the quick coupler.</summary>
    public static readonly SrgbColor Steel = new(0.5f, 0.52f, 0.55f);

    /// <summary>Piston rods.</summary>
    public static readonly SrgbColor Chrome = new(0.8f, 0.82f, 0.85f);

    /// <summary>Pins, bosses, the slewing ring and the exhaust.</summary>
    public static readonly SrgbColor Dark = new(0.1f, 0.1f, 0.1f);

    /// <summary>Rubber hydraulic hoses.</summary>
    public static readonly SrgbColor Hose = new(0.06f, 0.06f, 0.07f);

    /// <summary>Tinted cab glass.</summary>
    public static readonly SrgbColor Glass = new(0.25f, 0.4f, 0.5f);
}

/// <summary>
/// Builds the procedural low-poly mesh of each component in its local frame, from its parameters. Every mesh
/// stays inside the component's declared <see cref="IExcavatorComponent.Bounds"/>.
/// </summary>
public static class ExcavatorMeshes
{
    /// <summary>Barrels stop this short of the rod pin when the cylinder is fully retracted (meters).</summary>
    public const float BarrelClearance = 0.1f;

    /// <summary>How far the rod stays inside the barrel when the cylinder is fully extended (meters).</summary>
    public const float RodOverlap = 0.1f;

    /// <summary>Side faces of round parts: wheels, sprockets, idlers, rollers, pin bosses and the slewing ring.</summary>
    public const int RoundSegments = 24;

    /// <summary>Side faces of thin tubes: hydraulic cylinder barrels and rods, the exhaust.</summary>
    public const int CylinderSegments = 16;

    /// <summary>Bevel of the house's blocks and the cab (meters); thin blocks get at most 40 % of their thickness.</summary>
    public const float HouseChamfer = 0.06f;

    /// <summary>Bevel of the counterweight, a heavy casting with broad rounded edges (meters).</summary>
    public const float CounterweightChamfer = 0.15f;

    /// <summary>Radius of a bolt head (across its corners, meters).</summary>
    public const float BoltRadius = 0.04f;

    /// <summary>Height of a bolt head (meters).</summary>
    public const float BoltHeight = 0.03f;

    /// <summary>Sides of a bolt head: hexagonal.</summary>
    public const int BoltSegments = 6;

    /// <summary>Where the boom's pipes start, as a share of the foot-to-knee distance.</summary>
    public const float PipeStartShare = 0.12f;

    /// <summary>Sides of hoses, pipes and their fittings.</summary>
    public const int HoseSegments = 8;

    /// <summary>Radius of a hose fitting (meters): a short steel sleeve the hose ends in.</summary>
    public const float FittingRadius = HoseRouting.Radius * 1.4f;

    /// <summary>How far a fitting reaches out of the surface it sits on, along the hose (meters).</summary>
    public const float FittingLength = 0.05f;

    /// <summary>Builds the mesh of <paramref name="component"/>.</summary>
    /// <exception cref="NotSupportedException">No mesh builder exists for the component's type.</exception>
    public static Mesh Build(IExcavatorComponent component) => component switch
    {
        TrackedUndercarriage tracked => Build(tracked),
        WheeledUndercarriage wheeled => Build(wheeled),
        UpperStructure house => Build(house),
        Boom boom => Build(boom),
        Stick stick => Build(stick),
        Bucket bucket => BuildBucket(bucket.Profile, bucket.Width, bucket.TeethCount),
        DitchBucket ditch => BuildBucket(ditch.Profile, ditch.Width, teethCount: 0),
        null => throw new ArgumentNullException(nameof(component)),
        _ => throw new NotSupportedException($"No mesh builder for {component.GetType().Name}."),
    };

    /// <summary>
    /// The soil a full <paramref name="tool"/> holds, in the tool frame: its side profile between the side plates, level
    /// with the opening. <see cref="FillPivot"/> is the point to scale it about for a partly filled tool.
    /// </summary>
    /// <exception cref="NotSupportedException">The tool is not a bucket.</exception>
    public static Mesh BuildFill(ITool tool)
    {
        var profile = ProfileOf(tool);
        var corners = profile.Corners;
        Span<Vector2> outline = stackalloc Vector2[corners.Count];
        for (var i = 0; i < outline.Length; i++)
        {
            outline[i] = corners[i];
        }

        return new MeshBuilder()
            .AddPrism(outline, tool.Width - (2 * BucketProfile.PlateThickness), Vector3.Zero, SoilColors.Soil.Linear)
            .Build();
    }

    /// <summary>
    /// The deepest point of the bucket (the back of the shell) in the tool frame: scaling the fill mesh about it keeps
    /// the soil inside the bucket.
    /// </summary>
    /// <exception cref="NotSupportedException">The tool is not a bucket.</exception>
    public static Vector3 FillPivot(ITool tool) => new(ProfileOf(tool).Back, 0);

    private static BucketProfile ProfileOf(ITool tool) => tool switch
    {
        Bucket bucket => bucket.Profile,
        DitchBucket ditch => ditch.Profile,
        null => throw new ArgumentNullException(nameof(tool)),
        _ => throw new NotSupportedException($"No fill mesh for {tool.GetType().Name}."),
    };

    /// <summary>Two tracks (shoes, sprocket, idler, rollers), the car body and the slewing ring.</summary>
    public static Mesh Build(TrackedUndercarriage tracked)
    {
        ArgumentNullException.ThrowIfNull(tracked);
        var builder = new MeshBuilder();
        var halfLength = tracked.Length / 2;
        var height = tracked.TrackHeight;
        var chamfer = height * 0.35f;
        ReadOnlySpan<Vector2> belt =
        [
            new(-halfLength + chamfer, 0), new(halfLength - chamfer, 0), new(halfLength, chamfer), new(halfLength, height - chamfer),
            new(halfLength - chamfer, height), new(-halfLength + chamfer, height), new(-halfLength, height - chamfer), new(-halfLength, chamfer),
        ];
        const float Cap = 0.04f;
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var z = side * tracked.TrackGauge / 2;
            builder.AddPrism(belt, tracked.ShoeWidth - (2 * Cap), new Vector3(0, 0, z), ExcavatorPalette.Track.Linear);

            // Sprocket, idler and rollers show on the outer face.
            var outer = z + (side * ((tracked.ShoeWidth / 2) - (Cap / 2)));
            var wheelRadius = (height / 2) - 0.08f;
            AddRound(builder, new Vector2(-halfLength + chamfer + 0.05f, height / 2), wheelRadius, Cap, outer, ExcavatorPalette.Undercarriage.Linear);
            AddRound(builder, new Vector2(halfLength - chamfer - 0.05f, height / 2), wheelRadius, Cap, outer, ExcavatorPalette.Undercarriage.Linear);
            for (var i = 0; i < 4; i++)
            {
                var x = (-halfLength * 0.45f) + (i * halfLength * 0.3f);
                AddRound(builder, new Vector2(x, 0.17f), 0.1f, Cap, outer, ExcavatorPalette.Undercarriage.Linear);
            }
        }

        const float RingThickness = 0.12f;
        var bodyTop = tracked.SlewingRingHeight - RingThickness;
        AddBox(builder, new Vector3(-halfLength * 0.5f, height * 0.45f, -(tracked.TrackGauge - tracked.ShoeWidth) / 2), new Vector3(halfLength * 0.5f, bodyTop, (tracked.TrackGauge - tracked.ShoeWidth) / 2), ExcavatorPalette.Undercarriage.Linear);
        builder.AddCylinder(new Vector3(0, bodyTop + (RingThickness / 2), 0), 0.95f, RingThickness, RoundSegments, ExcavatorPalette.Dark.Linear, SideShading.Smooth);
        return builder.Build();
    }

    /// <summary>Chassis frame, two axles, four wheels with hubs and the slewing ring.</summary>
    public static Mesh Build(WheeledUndercarriage wheeled)
    {
        ArgumentNullException.ThrowIfNull(wheeled);
        var builder = new MeshBuilder();
        const float RingThickness = 0.12f;
        const float HubDepth = 0.04f;
        var chassisTop = wheeled.SlewingRingHeight - RingThickness;
        var halfLength = wheeled.ChassisLength / 2;
        AddBox(builder, new Vector3(-halfLength, wheeled.WheelRadius * 0.9f, -0.6f), new Vector3(halfLength, chassisTop, 0.6f), ExcavatorPalette.Undercarriage.Linear);
        foreach (var x in (ReadOnlySpan<float>)[-wheeled.Wheelbase / 2, wheeled.Wheelbase / 2])
        {
            AddBox(builder, new Vector3(x - 0.12f, wheeled.WheelRadius - 0.12f, -wheeled.AxleTrack / 2), new Vector3(x + 0.12f, wheeled.WheelRadius + 0.12f, wheeled.AxleTrack / 2), ExcavatorPalette.Dark.Linear);
        }

        foreach (var center in wheeled.WheelCenters)
        {
            var side = MathF.Sign(center.Z);
            AddRound(builder, new Vector2(center.X, center.Y), wheeled.WheelRadius, wheeled.WheelWidth - (2 * HubDepth), center.Z, ExcavatorPalette.Tire.Linear);
            AddRound(builder, new Vector2(center.X, center.Y), wheeled.WheelRadius * 0.5f, HubDepth, center.Z + (side * ((wheeled.WheelWidth / 2) - (HubDepth / 2))), ExcavatorPalette.Steel.Linear);
        }

        builder.AddCylinder(new Vector3(0, chassisTop + (RingThickness / 2), 0), 0.95f, RingThickness, RoundSegments, ExcavatorPalette.Dark.Linear, SideShading.Smooth);
        return builder.Build();
    }

    /// <summary>
    /// Deck, counterweight, engine hood, tank, boom foot bracket, cab and exhaust. Every block is a chamfered box
    /// (<see cref="HouseChamfer"/>, the counterweight <see cref="CounterweightChamfer"/>), so the silhouette shows lit
    /// bevels; two bolt heads sit on the counterweight.
    /// </summary>
    public static Mesh Build(UpperStructure house)
    {
        ArgumentNullException.ThrowIfNull(house);
        var builder = new MeshBuilder();
        var halfWidth = house.Width / 2;
        var deck = house.DeckHeight;
        var hoodTop = deck + house.EngineHoodHeight;
        var counterweightFront = -house.TailRadius + house.CounterweightLength;
        var counterweightTop = hoodTop + 0.05f;
        var cabRear = house.FrontLength - house.CabLength;

        AddChamfered(builder, new Vector3(counterweightFront, 0, -halfWidth), new Vector3(house.FrontLength, deck, halfWidth), HouseChamfer, ExcavatorPalette.Body.Linear);
        AddChamfered(builder, new Vector3(-house.TailRadius, 0, -halfWidth), new Vector3(counterweightFront, counterweightTop, halfWidth), CounterweightChamfer, ExcavatorPalette.Body.Linear);
        AddChamfered(builder, new Vector3(counterweightFront, deck, -halfWidth), new Vector3(cabRear, hoodTop, halfWidth), HouseChamfer, ExcavatorPalette.Body.Linear);
        AddChamfered(builder, new Vector3(cabRear, deck, 0.5f), new Vector3(house.FrontLength, deck + (house.EngineHoodHeight * 0.75f), halfWidth), HouseChamfer, ExcavatorPalette.Body.Linear);
        AddChamfered(builder, new Vector3(house.BoomPin.X - 0.3f, deck, -0.3f), new Vector3(MathF.Min(house.BoomPin.X + 0.3f, house.FrontLength), house.BoomPin.Y, 0.3f), HouseChamfer, ExcavatorPalette.Body.Linear);
        builder.AddCylinder(new Vector3(counterweightFront + 0.5f, hoodTop + 0.2f, halfWidth * 0.5f), 0.06f, 0.4f, CylinderSegments, ExcavatorPalette.Dark.Linear, SideShading.Smooth);

        // Bolt heads holding the counterweight, on its flat top.
        var boltX = -house.TailRadius + (house.CounterweightLength / 2);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            builder.AddCylinder(new Vector3(boltX, counterweightTop + (BoltHeight / 2), side * halfWidth * 0.6f), BoltRadius, BoltHeight, BoltSegments, ExcavatorPalette.Dark.Linear);
        }

        // Cab: yellow lower body, tinted glass (set in slightly), yellow roof.
        var cabRight = -halfWidth + house.CabWidth;
        var top = deck + house.CabHeight;
        const float Inset = 0.02f;
        AddChamfered(builder, new Vector3(cabRear, deck, -halfWidth), new Vector3(house.FrontLength, deck + 0.45f, cabRight), HouseChamfer, ExcavatorPalette.Body.Linear);
        AddChamfered(builder, new Vector3(cabRear + Inset, deck + 0.45f, -halfWidth + Inset), new Vector3(house.FrontLength - Inset, top - 0.08f, cabRight - Inset), HouseChamfer, ExcavatorPalette.Glass.Linear);
        AddChamfered(builder, new Vector3(cabRear, top - 0.08f, -halfWidth), new Vector3(house.FrontLength, top, cabRight), HouseChamfer, ExcavatorPalette.Body.Linear);
        return builder.Build();
    }

    /// <summary>
    /// Two tapered segments bent at the knee, pin bosses with their lock bolts, the cylinder lugs and the steel pipes
    /// that feed the stick cylinder.
    /// </summary>
    public static Mesh Build(Boom boom)
    {
        ArgumentNullException.ThrowIfNull(boom);
        var builder = new MeshBuilder();
        var tip = new Vector2(boom.Length, 0);
        AddBeam(builder, Vector2.Zero, boom.Knee, boom.FootHeight / 2, boom.KneeHeight / 2, boom.Width, 0, ExcavatorPalette.Body.Linear);
        AddBeam(builder, boom.Knee, tip, boom.KneeHeight / 2, boom.TipHeight / 2, boom.Width, 0, ExcavatorPalette.Body.Linear);
        AddRound(builder, boom.Knee, boom.KneeHeight / 2, boom.Width, 0, ExcavatorPalette.Body.Linear);
        AddRound(builder, Vector2.Zero, boom.FootHeight / 2, boom.Width + 0.04f, 0, ExcavatorPalette.Dark.Linear);
        AddRound(builder, tip, boom.TipHeight / 2, boom.Width + 0.04f, 0, ExcavatorPalette.Dark.Linear);

        // The bolts that lock the foot and stick pins, on the outer faces of the bosses.
        foreach (var pin in (ReadOnlySpan<Vector2>)[Vector2.Zero, tip])
        {
            foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
            {
                AddBoltHead(builder, pin, side * ((boom.Width / 2) + 0.02f), side * BoltHeight, ExcavatorPalette.Steel.Linear);
            }
        }

        // Lugs for the boom cylinder rods (both sides) and the stick cylinder base (on top).
        var rod = boom.BoomCylinderRodPin;
        var lugReach = MathF.Abs(rod.Z) + (Boom.LugSize / 2);
        AddBox(builder, new Vector3(rod.X - (Boom.LugSize / 2), rod.Y - Boom.LugSize, -lugReach), new Vector3(rod.X + (Boom.LugSize / 2), rod.Y + 0.2f, lugReach), ExcavatorPalette.Dark.Linear);
        var stickBase = boom.StickCylinderBase;
        AddBox(builder, new Vector3(stickBase.X - Boom.LugSize, boom.Knee.Y, stickBase.Z - 0.15f), new Vector3(stickBase.X + Boom.LugSize, stickBase.Y + Boom.LugSize, stickBase.Z + 0.15f), ExcavatorPalette.Body.Linear);

        // Steel pipes along the boom's back feed the stick cylinder; its hoses leave their fittings near the knee.
        var lift = HoseRouting.BoomUpperNormal(boom) * HoseRouting.PipeLift;
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var across = side * HoseRouting.PipeAcross;
            var start = new Vector3(HoseRouting.BoomUpperEdge(boom, PipeStartShare) + lift, across);
            var end = HoseRouting.BoomPipeEnd(boom, across);
            builder.AddSweptTube([start, end], HoseRouting.Radius, HoseSegments, ExcavatorPalette.Steel.Linear, capped: true);
            AddFitting(builder, end, HoseRouting.BoomPortExit);
            AddFitting(builder, start, Vector3.Normalize(start - end));
        }

        return builder.Build();
    }

    /// <summary>Tapered main beam, the lever behind the pin, pin bosses, the tool cylinder bracket and its valve block.</summary>
    public static Mesh Build(Stick stick)
    {
        ArgumentNullException.ThrowIfNull(stick);
        var builder = new MeshBuilder();
        var lever = new Vector2(stick.StickCylinderRodPin.X, stick.StickCylinderRodPin.Y);
        var tip = new Vector2(stick.Length, 0);
        AddBeam(builder, Vector2.Zero, tip, stick.RootHeight / 2, stick.TipHeight / 2, stick.Width, 0, ExcavatorPalette.Body.Linear);
        AddBeam(builder, Vector2.Zero, lever, stick.RootHeight / 4, Stick.LugSize * 0.8f, stick.Width * 0.8f, 0, ExcavatorPalette.Body.Linear);
        AddRound(builder, Vector2.Zero, stick.RootHeight / 2, stick.Width, 0, ExcavatorPalette.Dark.Linear);
        AddRound(builder, tip, stick.TipHeight / 2, stick.Width, 0, ExcavatorPalette.Dark.Linear);
        AddRound(builder, lever, Stick.LugSize, stick.Width * 0.6f, 0, ExcavatorPalette.Dark.Linear);
        var toolBase = stick.ToolCylinderBase;
        AddBox(builder, new Vector3(toolBase.X - Stick.LugSize, 0, -0.12f), new Vector3(toolBase.X + Stick.LugSize, toolBase.Y + (Stick.LugSize / 2), 0.12f), ExcavatorPalette.Body.Linear);

        // The valve block that feeds the tool cylinder: its hoses leave fittings on top, one on each side.
        var valveX = HoseRouting.ValveBlockX(stick);
        var valveTop = HoseRouting.StickTop(stick, valveX) + HoseRouting.ValveBlockHeight;
        AddChamfered(builder, new Vector3(valveX - 0.07f, valveTop - HoseRouting.ValveBlockHeight - 0.03f, -stick.Width / 2), new Vector3(valveX + 0.07f, valveTop, stick.Width / 2), 0.015f, ExcavatorPalette.Steel.Linear);
        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            AddFitting(builder, HoseRouting.StickValvePort(stick, side * HoseRouting.ValvePortAcross), Vector3.UnitY);
        }

        return builder.Build();
    }

    /// <summary>The quick coupler and the tool linkage, in the tool joint's frame (drawn with the tool's transform).</summary>
    public static Mesh BuildCoupler(Stick stick)
    {
        ArgumentNullException.ThrowIfNull(stick);
        var builder = new MeshBuilder();
        AddBox(builder, new Vector3(-0.2f, -0.05f, -stick.Width / 2), new Vector3(0.45f, 0.3f, stick.Width / 2), ExcavatorPalette.Steel.Linear);
        var link = new Vector2(stick.ToolLinkPin.X, stick.ToolLinkPin.Y);
        AddBeam(builder, Vector2.Zero, link, Stick.LugSize * 0.6f, Stick.LugSize * 0.6f, stick.Width * 0.6f, 0, ExcavatorPalette.Steel.Linear);
        AddRound(builder, link, Stick.LugSize * 0.8f, stick.Width * 0.7f, 0, ExcavatorPalette.Dark.Linear);
        return builder.Build();
    }

    /// <summary>Length of the barrel mesh: it ends <see cref="BarrelClearance"/> short of the rod pin when retracted.</summary>
    public static float BarrelLength(CylinderSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return spec.RetractedLength - BarrelClearance;
    }

    /// <summary>Length of the rod mesh: it still reaches <see cref="RodOverlap"/> into the barrel when fully extended.</summary>
    public static float RodLength(CylinderSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return spec.ExtendedLength - BarrelLength(spec) + RodOverlap;
    }

    /// <summary>The barrel: a yellow tube from the base pin along +Y.</summary>
    public static Mesh BuildBarrel(CylinderSpec spec)
    {
        var length = BarrelLength(spec);
        return new MeshBuilder().AddCylinder(new Vector3(0, length / 2, 0), spec.BarrelRadius, length, CylinderSegments, ExcavatorPalette.Body.Linear, SideShading.Smooth).Build();
    }

    /// <summary>
    /// The barrel with a fitting at the barrel port of every hose in <paramref name="hoses"/> (in the barrel frame), so
    /// the hoses end in steel sleeves.
    /// </summary>
    public static Mesh BuildBarrel(CylinderSpec spec, IEnumerable<HoseMount> hoses)
    {
        ArgumentNullException.ThrowIfNull(hoses);
        var length = BarrelLength(spec);
        var builder = new MeshBuilder().AddCylinder(new Vector3(0, length / 2, 0), spec.BarrelRadius, length, CylinderSegments, ExcavatorPalette.Body.Linear, SideShading.Smooth);
        foreach (var hose in hoses)
        {
            AddFitting(builder, hose.BarrelPort, hose.BarrelExit);
        }

        return builder.Build();
    }

    /// <summary>
    /// One straight hose piece: an open tube of <see cref="HoseRouting.Radius"/> from the origin to (0, 1, 0). The
    /// renderer stretches it along Y to each piece's length. Its smooth side wall has radial normals without a Y
    /// component, so that scale leaves them unit length and perpendicular to the axis.
    /// </summary>
    public static Mesh BuildHosePiece() =>
        new MeshBuilder().AddSweptTube([Vector3.Zero, Vector3.UnitY], HoseRouting.Radius, HoseSegments, ExcavatorPalette.Hose.Linear).Build();

    /// <summary>The piston rod: a chrome rod from the rod pin along +Y.</summary>
    public static Mesh BuildRod(CylinderSpec spec)
    {
        var length = RodLength(spec);
        return new MeshBuilder().AddCylinder(new Vector3(0, length / 2, 0), spec.RodRadius, length, CylinderSegments, ExcavatorPalette.Chrome.Linear, SideShading.Smooth).Build();
    }

    // Side plates, a shell of plates along every profile edge except the opening, and optional teeth.
    private static Mesh BuildBucket(BucketProfile profile, float width, int teethCount)
    {
        var builder = new MeshBuilder();
        var plate = BucketProfile.PlateThickness;
        var corners = profile.Corners;
        Span<Vector2> outline = stackalloc Vector2[corners.Count];
        for (var i = 0; i < outline.Length; i++)
        {
            outline[i] = corners[i];
        }

        foreach (var side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            builder.AddPrism(outline, plate, new Vector3(0, 0, side * ((width / 2) - (plate / 2))), ExcavatorPalette.Steel.Linear);
        }

        // Edges tip→bottom→back→top→opening edge; the opening (opening edge→tip) stays open.
        for (var i = 1; i < outline.Length; i++)
        {
            var from = outline[i];
            var to = outline[(i + 1) % outline.Length];
            AddBeam(builder, from, to, plate / 2, plate / 2, width - (2 * plate), 0, ExcavatorPalette.Steel.Linear);
        }

        // Teeth: wedges whose points lie exactly on the cutting edge.
        const float ToothLength = 0.18f;
        var tip = profile.Tip;
        ReadOnlySpan<Vector2> tooth = [new(tip.X - ToothLength, -0.05f), new(tip.X, 0), new(tip.X - ToothLength, 0.06f)];
        for (var i = 0; i < teethCount; i++)
        {
            var z = ((i + 0.5f) / teethCount * (width - (4 * plate))) - ((width / 2) - (2 * plate));
            builder.AddPrism(tooth, 0.08f, new Vector3(0, 0, z), ExcavatorPalette.Dark.Linear);
        }

        return builder.Build();
    }

    // A plate between two points in the XY plane, extruded along Z: a convex trapezoid with half heights
    // halfFrom/halfTo perpendicular to the segment.
    private static void AddBeam(MeshBuilder builder, Vector2 from, Vector2 to, float halfFrom, float halfTo, float depth, float z, Vector3 color)
    {
        var direction = Vector2.Normalize(to - from);
        var normal = new Vector2(-direction.Y, direction.X);
        ReadOnlySpan<Vector2> profile = [from - (normal * halfFrom), to - (normal * halfTo), to + (normal * halfTo), from + (normal * halfFrom)];
        builder.AddPrism(profile, depth, new Vector3(0, 0, z), color);
    }

    // A round part whose axis is parallel to Z (pin boss, wheel, roller): smooth side wall, flat faces.
    private static void AddRound(MeshBuilder builder, Vector2 center, float radius, float depth, float z, Vector3 color)
    {
        Span<Vector2> profile = stackalloc Vector2[RoundSegments];
        for (var i = 0; i < RoundSegments; i++)
        {
            var angle = 2 * MathF.PI * i / RoundSegments;
            profile[i] = center + new Vector2(radius * MathF.Cos(angle), radius * MathF.Sin(angle));
        }

        builder.AddPrism(profile, depth, new Vector3(0, 0, z), color, SideShading.Smooth);
    }

    private static void AddBox(MeshBuilder builder, Vector3 min, Vector3 max, Vector3 color) =>
        builder.AddBox((min + max) / 2, max - min, color);

    // A hose fitting: a short capped steel sleeve at a port, reaching out along the hose's exit direction.
    private static void AddFitting(MeshBuilder builder, Vector3 port, Vector3 exit)
    {
        var direction = Vector3.Normalize(exit);
        builder.AddSweptTube([port - (direction * 0.01f), port + (direction * FittingLength)], FittingRadius, HoseSegments, ExcavatorPalette.Steel.Linear, capped: true);
    }

    // A chamfered box between two corners; the chamfer shrinks to 40 % of the thinnest side for thin plates.
    private static void AddChamfered(MeshBuilder builder, Vector3 min, Vector3 max, float chamfer, Vector3 color)
    {
        var size = max - min;
        var thinnest = MathF.Min(size.X, MathF.Min(size.Y, size.Z));
        builder.AddChamferedBox((min + max) / 2, size, MathF.Min(chamfer, thinnest * 0.4f), color);
    }

    // A hexagonal bolt head (or nut) whose axis is parallel to Z, from z to z + height (height negative: toward −Z).
    private static void AddBoltHead(MeshBuilder builder, Vector2 center, float z, float height, Vector3 color)
    {
        Span<Vector2> profile = stackalloc Vector2[BoltSegments];
        for (var i = 0; i < BoltSegments; i++)
        {
            var angle = (2 * MathF.PI * i / BoltSegments) + (MathF.PI / BoltSegments);
            profile[i] = center + new Vector2(BoltRadius * MathF.Cos(angle), BoltRadius * MathF.Sin(angle));
        }

        builder.AddPrism(profile, MathF.Abs(height), new Vector3(0, 0, z + (height / 2)), color);
    }
}
