using System.Numerics;

namespace Bagger.Core.Excavators;

/// <summary>
/// A hydraulic hose between a port on a component and a port on a cylinder's barrel. The barrel swings about its
/// base pin while the joint moves, so the hose crosses that pivot and changes shape with the joint: it is routed every
/// frame (<see cref="HoseRouting"/>) instead of being part of a component's mesh.
/// </summary>
/// <param name="Name">Identifier, e.g. <c>"boom-right-cap"</c>.</param>
/// <param name="Cylinder">Index of the cylinder in <see cref="ExcavatorDefinition.Cylinders"/>.</param>
/// <param name="Port">The fixed port, in the frame of the component holding the cylinder's base pin.</param>
/// <param name="PortExit">Unit direction the hose leaves the fixed port, in that frame.</param>
/// <param name="BarrelPort">The port on the barrel, in the barrel frame (<see cref="HoseRouting.BarrelFrame"/>).</param>
/// <param name="BarrelExit">Unit direction the hose leaves the barrel port, in the barrel frame.</param>
public sealed record HoseMount(string Name, int Cylinder, Vector3 Port, Vector3 PortExit, Vector3 BarrelPort, Vector3 BarrelExit);

/// <summary>
/// Routes the joint-crossing hoses: each one is <see cref="Pieces"/> straight pieces between
/// <see cref="Waypoints"/> waypoints computed from the current pin and port positions. Nothing is simulated and no
/// state is kept, so the same pose always gives the same hoses.
/// </summary>
/// <remarks>
/// The waypoints lie on a cubic Bézier curve from the fixed port to the barrel port whose handles leave each port
/// along its exit direction (<see cref="HandleShare"/> of the distance between the ports), so the hose bends gently
/// out of both fittings. The inner waypoints then sag by <see cref="Sag"/> toward the base component's local −Y (its
/// "gravity"), a fixed offset that keeps them deterministic.
/// </remarks>
public static class HoseRouting
{
    /// <summary>Waypoints of a hose, ports included.</summary>
    public const int Waypoints = 4;

    /// <summary>Straight pieces of a hose: one between each pair of consecutive waypoints.</summary>
    public const int Pieces = Waypoints - 1;

    /// <summary>Outer radius of a hose (meters).</summary>
    public const float Radius = 0.025f;

    /// <summary>How far the inner waypoints sag toward the base component's −Y (meters).</summary>
    public const float Sag = 0.04f;

    /// <summary>Length of the curve's handles as a share of the distance between the ports.</summary>
    public const float HandleShare = 0.35f;

    /// <summary>
    /// Largest angle between consecutive pieces anywhere in the joints' ranges (radians, 120°): a sharper bend would
    /// read as a kink.
    /// </summary>
    public const float MaxBend = 2 * MathF.PI / 3;

    /// <summary>Shortest a hose may get anywhere in the joints' ranges, as a share of its rest length (at the default pose).</summary>
    public const float MinStretch = 0.9f;

    /// <summary>Longest a hose may get anywhere in the joints' ranges, as a share of its rest length (at the default pose).</summary>
    public const float MaxStretch = 1.25f;

    /// <summary>
    /// How far a waypoint may leave the box around the two components the cylinder connects (their world bounds), in
    /// meters: the hose's radius plus its sag and the fittings' reach.
    /// </summary>
    public const float ContainmentMargin = 0.15f;

    /// <summary>
    /// The hoses of an assembly: two per cylinder (cap end and rod end), routed from the component that holds the
    /// cylinder's base pin to fittings near the barrel's base. Ports are derived from the components' parameters.
    /// </summary>
    public static IReadOnlyList<HoseMount> Layout(ExcavatorDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var house = definition.UpperStructure;
        var boom = definition.Boom;
        var stick = definition.Stick;
        var hoses = new List<HoseMount>(2 * definition.Cylinders.Count);
        for (var i = 0; i < definition.Cylinders.Count; i++)
        {
            var cylinder = definition.Cylinders[i];
            var radius = cylinder.Spec.BarrelRadius;
            var anchor = cylinder.BaseAnchor;
            foreach (var (end, side) in (ReadOnlySpan<(string, float)>)[("cap", -1f), ("rod", 1f)])
            {
                var name = $"{cylinder.Name}-{end}";
                var along = (cylinder.Joint == JointKind.Boom ? BoomBarrelPortAlong : BarrelPortAlong) * cylinder.Spec.RetractedLength;
                if (cylinder.Joint == JointKind.Boom)
                {
                    // From the house's front face, under the barrel, up to two fittings side by side on its underside.
                    var across = side * HoseSpacing / 2;
                    hoses.Add(new HoseMount(
                        name,
                        i,
                        new Vector3(house.FrontLength, house.DeckHeight * 0.55f, anchor.Z + across),
                        Vector3.UnitX,
                        new Vector3(MathF.Sqrt((radius * radius) - (across * across)), along, across),
                        BoomBarrelExit));
                    continue;
                }

                // From the ends of the static pipes on the boom's back (stick cylinder) or the stick's top (tool
                // cylinder), one on each side of the base lug, to fittings on the barrel's flanks.
                var flank = new Vector3(-radius * 0.5f, along, side * radius * 0.866f);
                var exit = Vector3.Normalize(new Vector3(-0.6f, -1f, side * 0.5f));
                hoses.Add(cylinder.Joint == JointKind.Stick
                    ? new HoseMount(name, i, BoomPipeEnd(boom, side * PipeAcross), BoomPortExit, flank, exit)
                    : new HoseMount(name, i, StickValvePort(stick, side * ValvePortAcross), Vector3.UnitY, flank, exit));
            }
        }

        return hoses;
    }

    /// <summary>Distance between the two hoses of a boom cylinder, center to center (meters).</summary>
    public const float HoseSpacing = 0.08f;

    /// <summary>
    /// How far the static pipes on the boom's back run from the arm plane (meters): beside the stick cylinder's base
    /// lug, one pipe on each side.
    /// </summary>
    public const float PipeAcross = 0.17f;

    /// <summary>Where the barrel's fittings sit along its axis, as a share of the cylinder's retracted length.</summary>
    public const float BarrelPortAlong = 0.3f;

    /// <summary>
    /// Where the boom cylinders' fittings sit along the barrel: farther out than on the arm, because the barrels start
    /// inside the house.
    /// </summary>
    public const float BoomBarrelPortAlong = 0.35f;

    /// <summary>
    /// The end of a static pipe on the boom's back (in the boom frame) for a hose at <paramref name="across"/>: on the
    /// first segment's upper edge, ahead of the knee and behind the stick cylinder's base lug.
    /// </summary>
    public static Vector3 BoomPipeEnd(Boom boom, float across)
    {
        ArgumentNullException.ThrowIfNull(boom);
        var top = BoomUpperEdge(boom, PipeEndShare);
        return new Vector3(top + (BoomUpperNormal(boom) * PipeLift), across);
    }

    /// <summary>Direction the stick cylinder's hoses leave the ends of the boom's pipes (boom frame): up and forward.</summary>
    public static readonly Vector3 BoomPortExit = Vector3.Normalize(new Vector3(1, 0.7f, 0));

    /// <summary>Direction the boom cylinders' hoses leave the barrel (barrel frame): out of its underside, toward the base.</summary>
    public static readonly Vector3 BoomBarrelExit = Vector3.Normalize(new Vector3(1, -0.4f, 0));

    /// <summary>
    /// How far the valve block's two ports sit from the arm plane (meters): beside the tool cylinder's base bracket,
    /// with their fittings inside the stick's width.
    /// </summary>
    public const float ValvePortAcross = 0.15f;

    /// <summary>Height of the valve block on the stick's top that feeds the tool cylinder (meters).</summary>
    public const float ValveBlockHeight = 0.07f;

    /// <summary>
    /// A port on top of the valve block on the stick (in the stick frame) for a hose at <paramref name="across"/>: just
    /// ahead of the root boss, behind the tool cylinder's base bracket. Its hoses leave straight up (stick +Y).
    /// </summary>
    public static Vector3 StickValvePort(Stick stick, float across)
    {
        ArgumentNullException.ThrowIfNull(stick);
        var x = ValveBlockX(stick);
        return new Vector3(x, StickTop(stick, x) + ValveBlockHeight, across);
    }

    /// <summary>Where the stick's valve block sits along the stick (stick frame).</summary>
    internal static float ValveBlockX(Stick stick) => stick.ToolCylinderBase.X - Stick.LugSize - 0.12f;

    /// <summary>How far the pipes' centers sit above the surface they run on (meters): they rest on it.</summary>
    public const float PipeLift = Radius;

    /// <summary>Where the boom's pipes end along its first segment, as a share of the foot-to-knee distance.</summary>
    public const float PipeEndShare = 0.7f;

    /// <summary>The boom's first segment's upper edge at <paramref name="share"/> from the foot to the knee (boom frame).</summary>
    internal static Vector2 BoomUpperEdge(Boom boom, float share)
    {
        var normal = BoomUpperNormal(boom);
        var foot = normal * (boom.FootHeight / 2);
        var knee = boom.Knee + (normal * (boom.KneeHeight / 2));
        return Vector2.Lerp(foot, knee, share);
    }

    /// <summary>Unit normal of the boom's first segment, pointing up away from its back.</summary>
    internal static Vector2 BoomUpperNormal(Boom boom)
    {
        var direction = Vector2.Normalize(boom.Knee);
        return new Vector2(-direction.Y, direction.X);
    }

    /// <summary>Height of the stick's upper edge at <paramref name="x"/> (stick frame).</summary>
    internal static float StickTop(Stick stick, float x)
    {
        var direction = Vector2.Normalize(new Vector2(stick.Length, 0));
        var normal = new Vector2(-direction.Y, direction.X);
        var root = normal * (stick.RootHeight / 2);
        var tip = new Vector2(stick.Length, 0) + (normal * (stick.TipHeight / 2));
        return root.Y + ((tip.Y - root.Y) * ((x - root.X) / (tip.X - root.X)));
    }

    /// <summary>
    /// The barrel's frame: origin at the base pin, +Y toward the rod pin, +Z along the arm plane's normal (the house's
    /// Z axis). The barrel mesh is drawn with exactly this transform.
    /// </summary>
    public static Matrix4x4 BarrelFrame(CylinderPose cylinder, in Matrix4x4 house) =>
        ExcavatorRenderer.AlongY(cylinder.Base, cylinder.Rod - cylinder.Base, house);

    /// <summary>World position of hose <paramref name="hose"/>'s fixed port.</summary>
    public static Vector3 PortPosition(ExcavatorDefinition definition, ExcavatorTransforms transforms, HoseMount hose)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(transforms);
        ArgumentNullException.ThrowIfNull(hose);
        return Vector3.Transform(hose.Port, transforms[definition.Cylinders[hose.Cylinder].BaseFrame]);
    }

    /// <summary>World position of hose <paramref name="hose"/>'s port on the barrel.</summary>
    public static Vector3 BarrelPortPosition(ExcavatorTransforms transforms, HoseMount hose)
    {
        ArgumentNullException.ThrowIfNull(transforms);
        ArgumentNullException.ThrowIfNull(hose);
        return Vector3.Transform(hose.BarrelPort, BarrelFrame(transforms.Cylinders[hose.Cylinder], transforms[ComponentKind.UpperStructure]));
    }

    /// <summary>
    /// Writes the <see cref="Waypoints"/> waypoints of <paramref name="hose"/> in world space: the first is the fixed
    /// port, the last the barrel port. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="waypoints"/> holds fewer than <see cref="Waypoints"/> points.</exception>
    public static void Route(ExcavatorDefinition definition, ExcavatorTransforms transforms, HoseMount hose, Span<Vector3> waypoints)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(transforms);
        ArgumentNullException.ThrowIfNull(hose);
        if (waypoints.Length < Waypoints)
        {
            throw new ArgumentException($"Needs room for {Waypoints} waypoints.", nameof(waypoints));
        }

        var baseFrame = transforms[definition.Cylinders[hose.Cylinder].BaseFrame];
        var barrel = BarrelFrame(transforms.Cylinders[hose.Cylinder], transforms[ComponentKind.UpperStructure]);
        var start = Vector3.Transform(hose.Port, baseFrame);
        var end = Vector3.Transform(hose.BarrelPort, barrel);
        var handle = HandleShare * Vector3.Distance(start, end);
        var startHandle = start + (Vector3.Normalize(Vector3.TransformNormal(hose.PortExit, baseFrame)) * handle);
        var endHandle = end + (Vector3.Normalize(Vector3.TransformNormal(hose.BarrelExit, barrel)) * handle);
        var down = -Vector3.Normalize(new Vector3(baseFrame.M21, baseFrame.M22, baseFrame.M23));

        waypoints[0] = start;
        for (var k = 1; k < Pieces; k++)
        {
            var t = (float)k / Pieces;
            var u = 1 - t;
            var onCurve = (u * u * u * start) + (3 * u * u * t * startHandle) + (3 * u * t * t * endHandle) + (t * t * t * end);
            waypoints[k] = onCurve + (down * Sag);
        }

        waypoints[Pieces] = end;
    }

    /// <summary>Total length of the pieces between <paramref name="waypoints"/>.</summary>
    public static float Length(ReadOnlySpan<Vector3> waypoints)
    {
        var length = 0f;
        for (var k = 1; k < waypoints.Length; k++)
        {
            length += Vector3.Distance(waypoints[k - 1], waypoints[k]);
        }

        return length;
    }

    /// <summary>The largest angle between consecutive pieces (radians; 0 for a straight hose).</summary>
    public static float LargestBend(ReadOnlySpan<Vector3> waypoints)
    {
        var largest = 0f;
        for (var k = 1; k + 1 < waypoints.Length; k++)
        {
            largest = MathF.Max(largest, Bend(waypoints[k - 1], waypoints[k], waypoints[k + 1]));
        }

        return largest;
    }

    /// <summary>The angle between the piece arriving at <paramref name="joint"/> and the one leaving it (radians).</summary>
    public static float Bend(Vector3 before, Vector3 joint, Vector3 after)
    {
        var incoming = Vector3.Normalize(joint - before);
        var outgoing = Vector3.Normalize(after - joint);
        return MathF.Acos(Math.Clamp(Vector3.Dot(incoming, outgoing), -1f, 1f));
    }
}
