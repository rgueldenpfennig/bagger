using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Excavators;

/// <summary>
/// Adds an excavator's parts to an <see cref="InstanceBatch"/>. Each mesh (per component, the coupler, each cylinder
/// size and the hose piece) is built and uploaded once per graphics device and reused every frame and across respawns.
/// </summary>
public sealed class ExcavatorRenderer
{
    private readonly Dictionary<object, int> _meshes = [];
    private readonly Dictionary<int, BoundingBox> _localBounds = [];
    private IGraphicsDevice? _owner;
    private ExcavatorDefinition? _definition;
    private int[] _partMeshes = [];
    private int[] _barrelMeshes = [];
    private int[] _rodMeshes = [];
    private int _fillMesh = Unresolved;
    private int _hoseMesh = Unresolved;
    private IReadOnlyList<HoseMount> _hoses = [];
    private readonly Vector3[] _waypoints = new Vector3[HoseRouting.Waypoints];
    private Vector3 _fillPivot;

    /// <summary>Number of meshes uploaded to the current device.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>
    /// World-space box around every instance the last <see cref="AddInstances"/> call added (each mesh's own box,
    /// placed by its model matrix): what the sun's shadow map is fitted around.
    /// </summary>
    public BoundingBox Bounds { get; private set; }

    /// <summary>
    /// Appends one instance per part of <paramref name="excavator"/>: undercarriage, upper structure, boom,
    /// stick, tool, coupler, barrel and rod of every cylinder, <see cref="HoseRouting.Pieces"/> pieces per hose; and
    /// while the tool holds soil, the soil in it.
    /// </summary>
    public void AddInstances(IGraphicsDevice graphics, InstanceBatch batch, Excavator excavator)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(excavator);
        if (!ReferenceEquals(_owner, graphics))
        {
            _meshes.Clear();
            _localBounds.Clear();
            _owner = graphics;
            _definition = null;
        }

        var definition = excavator.Definition;
        if (!ReferenceEquals(_definition, definition))
        {
            ResolveMeshes(graphics, definition);
        }

        var transforms = excavator.Transforms;
        _hasBounds = false;
        for (var i = 0; i < ComponentCount; i++)
        {
            Add(batch, _partMeshes[i], transforms[(ComponentKind)i]);
        }

        Add(batch, _partMeshes[ComponentCount], transforms[ComponentKind.Tool]);
        var house = transforms[ComponentKind.UpperStructure];
        for (var i = 0; i < transforms.Cylinders.Count; i++)
        {
            var cylinder = transforms.Cylinders[i];
            var axis = cylinder.Rod - cylinder.Base;
            Add(batch, _barrelMeshes[i], AlongY(cylinder.Base, axis, house));
            Add(batch, _rodMeshes[i], AlongY(cylinder.Rod, -axis, house));
        }

        AddHoses(batch, definition, transforms, house);

        if (excavator.IsHoldingSoil)
        {
            var scale = FillScale(excavator.FillVolume / definition.Tool.Capacity);
            Add(batch, ResolveFill(graphics, definition.Tool), Matrix4x4.CreateScale(new Vector3(scale, scale, 1), _fillPivot) * transforms[ComponentKind.Tool]);
        }
    }

    /// <summary>
    /// The model matrix of a hose piece from <paramref name="from"/> to <paramref name="to"/>: the unit piece
    /// (<see cref="ExcavatorMeshes.BuildHosePiece"/>) turned onto the segment and stretched along its axis only.
    /// </summary>
    /// <remarks>
    /// The shader transforms normals with <c>mat3(u_model)</c>, which is only correct for rigid or uniformly scaled
    /// matrices. This one scales local Y alone, and the piece's smooth radial normals have no Y component, so they come
    /// out exactly as the rigid part turns them: unit length and perpendicular to the piece. The piece is open (no caps,
    /// whose ±Y normals would be scaled).
    /// </remarks>
    internal static Matrix4x4 HosePiece(Vector3 from, Vector3 to, in Matrix4x4 house)
    {
        var axis = to - from;
        var length = axis.Length();
        var y = axis / length;
        var hint = new Vector3(house.M31, house.M32, house.M33);
        if (MathF.Abs(Vector3.Dot(hint, y)) > 0.99f)
        {
            // A piece that runs across the arm plane: any perpendicular will do for a round tube.
            hint = new Vector3(house.M11, house.M12, house.M13);
        }

        var z = Vector3.Normalize(hint - (Vector3.Dot(hint, y) * y));
        var x = Vector3.Cross(y, z);
        return new Matrix4x4(
            x.X, x.Y, x.Z, 0,
            y.X * length, y.Y * length, y.Z * length, 0,
            z.X, z.Y, z.Z, 0,
            from.X, from.Y, from.Z, 1);
    }

    /// <summary>
    /// How far a hose piece reaches past an inner waypoint where it meets the next piece at <paramref name="bend"/>
    /// (radians): r · tan(bend / 2), so the outer walls of both pieces meet and no gap opens on the outside of the bend.
    /// Clamped at <see cref="HoseRouting.MaxBend"/>.
    /// </summary>
    internal static float JointOverlap(float bend) => HoseRouting.Radius * MathF.Tan(MathF.Min(bend, HoseRouting.MaxBend) / 2);

    // Each hose is routed from the current pins and ports and drawn as straight pieces of one shared mesh.
    private void AddHoses(InstanceBatch batch, ExcavatorDefinition definition, ExcavatorTransforms transforms, in Matrix4x4 house)
    {
        Span<Vector3> points = _waypoints;
        foreach (var hose in _hoses)
        {
            HoseRouting.Route(definition, transforms, hose, points);
            for (var k = 0; k < HoseRouting.Pieces; k++)
            {
                var from = points[k];
                var to = points[k + 1];
                var direction = Vector3.Normalize(to - from);
                if (k > 0)
                {
                    from -= direction * JointOverlap(HoseRouting.Bend(points[k - 1], points[k], points[k + 1]));
                }

                if (k + 2 < points.Length)
                {
                    to += direction * JointOverlap(HoseRouting.Bend(points[k], points[k + 1], points[k + 2]));
                }

                Add(batch, _hoseMesh, HosePiece(from, to, house));
            }
        }
    }

    /// <summary>
    /// How much the fill mesh is scaled in the bucket's side plane for a tool filled to <paramref name="fraction"/> of
    /// its capacity: the square root, so the soil's volume grows in proportion to the fill. Clamped to [0, 1].
    /// </summary>
    public static float FillScale(double fraction) => (float)Math.Sqrt(Math.Clamp(fraction, 0, 1));

    private const int ComponentCount = 5;
    private const int Unresolved = -1;

    private bool _hasBounds;

    /// <summary>The box around every vertex of <paramref name="mesh"/>, in its local frame.</summary>
    internal static BoundingBox MeshBounds(Mesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.VertexCount == 0)
        {
            return default;
        }

        var min = mesh.GetPosition(0);
        var max = min;
        for (var i = 1; i < mesh.VertexCount; i++)
        {
            var position = mesh.GetPosition(i);
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        return new BoundingBox(min, max);
    }

    // Adds an instance and grows Bounds by its placed box.
    private void Add(InstanceBatch batch, int mesh, in Matrix4x4 model)
    {
        batch.Add(mesh, model);
        var box = _localBounds[mesh].Transform(model);
        Bounds = _hasBounds ? Bounds.Union(box) : box;
        _hasBounds = true;
    }

    // The fill mesh is built the first time a tool holds soil, so a game without digging never uploads it.
    private int ResolveFill(IGraphicsDevice graphics, ITool tool)
    {
        if (_fillMesh == Unresolved)
        {
            _fillMesh = GetMesh(graphics, (tool, "fill"), tool, static t => ExcavatorMeshes.BuildFill(t));
        }

        return _fillMesh;
    }

    // Looks up (or builds) the meshes of a definition once, so drawing allocates nothing per frame.
    private void ResolveMeshes(IGraphicsDevice graphics, ExcavatorDefinition definition)
    {
        _partMeshes = new int[ComponentCount + 1];
        for (var i = 0; i < ComponentCount; i++)
        {
            var component = definition[(ComponentKind)i];
            _partMeshes[i] = GetMesh(graphics, component, component, static c => ExcavatorMeshes.Build(c));
        }

        _partMeshes[ComponentCount] = GetMesh(graphics, (definition.Stick, "coupler"), definition.Stick, static s => ExcavatorMeshes.BuildCoupler(s));
        var cylinders = definition.Cylinders;
        var hoses = HoseRouting.Layout(definition);
        _barrelMeshes = new int[cylinders.Count];
        _rodMeshes = new int[cylinders.Count];
        for (var i = 0; i < cylinders.Count; i++)
        {
            var spec = cylinders[i].Spec;
            var fittings = hoses.Where(hose => hose.Cylinder == i).ToArray();
            _barrelMeshes[i] = GetMesh(graphics, (spec, "barrel", cylinders[i].Joint), (spec, fittings), static s => ExcavatorMeshes.BuildBarrel(s.spec, s.fittings));
            _rodMeshes[i] = GetMesh(graphics, (spec, "rod"), spec, static s => ExcavatorMeshes.BuildRod(s));
        }

        _hoses = hoses;
        _hoseMesh = GetMesh(graphics, "hose", 0, static _ => ExcavatorMeshes.BuildHosePiece());
        _fillMesh = Unresolved;
        _fillPivot = ExcavatorMeshes.FillPivot(definition.Tool);
        _definition = definition;
    }

    /// <summary>
    /// A rigid transform that maps local +Y onto <paramref name="direction"/> and the origin onto
    /// <paramref name="origin"/>. Local Z follows the arm plane's normal (the house's Z axis), so round meshes
    /// keep a steady orientation.
    /// </summary>
    internal static Matrix4x4 AlongY(Vector3 origin, Vector3 direction, in Matrix4x4 house)
    {
        var y = Vector3.Normalize(direction);
        var hint = Vector3.Normalize(new Vector3(house.M31, house.M32, house.M33));
        var z = hint - (Vector3.Dot(hint, y) * y);
        z = Vector3.Normalize(z); // Cylinders lie in the arm plane, so the hint is never parallel to y.
        var x = Vector3.Cross(y, z);
        return new Matrix4x4(
            x.X, x.Y, x.Z, 0,
            y.X, y.Y, y.Z, 0,
            z.X, z.Y, z.Z, 0,
            origin.X, origin.Y, origin.Z, 1);
    }

    private int GetMesh<T>(IGraphicsDevice graphics, object key, T source, Func<T, Mesh> build)
    {
        if (!_meshes.TryGetValue(key, out var handle))
        {
            var mesh = build(source);
            handle = graphics.CreateMesh(mesh);
            _meshes.Add(key, handle);
            _localBounds[handle] = MeshBounds(mesh);
        }

        return handle;
    }
}
