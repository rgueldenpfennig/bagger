using System.Numerics;
using Bagger.Core.Graphics;

namespace Bagger.Core.Excavators;

/// <summary>
/// Adds an excavator's parts to an <see cref="InstanceBatch"/>. Each mesh (per component, the coupler and each
/// cylinder size) is built and uploaded once per graphics device and reused every frame and across respawns.
/// </summary>
public sealed class ExcavatorRenderer
{
    private readonly Dictionary<object, int> _meshes = [];
    private IGraphicsDevice? _owner;
    private ExcavatorDefinition? _definition;
    private int[] _partMeshes = [];
    private int[] _barrelMeshes = [];
    private int[] _rodMeshes = [];
    private int _fillMesh = Unresolved;
    private Vector3 _fillPivot;

    /// <summary>Number of meshes uploaded to the current device.</summary>
    public int MeshCount => _meshes.Count;

    /// <summary>
    /// Appends one instance per part of <paramref name="excavator"/>: undercarriage, upper structure, boom,
    /// stick, tool, coupler, and barrel and rod of every cylinder; and while the tool holds soil, the soil in it.
    /// </summary>
    public void AddInstances(IGraphicsDevice graphics, InstanceBatch batch, Excavator excavator)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(excavator);
        if (!ReferenceEquals(_owner, graphics))
        {
            _meshes.Clear();
            _owner = graphics;
            _definition = null;
        }

        var definition = excavator.Definition;
        if (!ReferenceEquals(_definition, definition))
        {
            ResolveMeshes(graphics, definition);
        }

        var transforms = excavator.Transforms;
        for (var i = 0; i < ComponentCount; i++)
        {
            batch.Add(_partMeshes[i], transforms[(ComponentKind)i]);
        }

        batch.Add(_partMeshes[ComponentCount], transforms[ComponentKind.Tool]);
        var house = transforms[ComponentKind.UpperStructure];
        for (var i = 0; i < transforms.Cylinders.Count; i++)
        {
            var cylinder = transforms.Cylinders[i];
            var axis = cylinder.Rod - cylinder.Base;
            batch.Add(_barrelMeshes[i], AlongY(cylinder.Base, axis, house));
            batch.Add(_rodMeshes[i], AlongY(cylinder.Rod, -axis, house));
        }

        if (excavator.IsHoldingSoil)
        {
            var scale = FillScale(excavator.FillVolume / definition.Tool.Capacity);
            batch.Add(ResolveFill(graphics, definition.Tool), Matrix4x4.CreateScale(new Vector3(scale, scale, 1), _fillPivot) * transforms[ComponentKind.Tool]);
        }
    }

    /// <summary>
    /// How much the fill mesh is scaled in the bucket's side plane for a tool filled to <paramref name="fraction"/> of
    /// its capacity: the square root, so the soil's volume grows in proportion to the fill. Clamped to [0, 1].
    /// </summary>
    public static float FillScale(double fraction) => (float)Math.Sqrt(Math.Clamp(fraction, 0, 1));

    private const int ComponentCount = 5;
    private const int Unresolved = -1;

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
        _barrelMeshes = new int[cylinders.Count];
        _rodMeshes = new int[cylinders.Count];
        for (var i = 0; i < cylinders.Count; i++)
        {
            var spec = cylinders[i].Spec;
            _barrelMeshes[i] = GetMesh(graphics, (spec, "barrel"), spec, static s => ExcavatorMeshes.BuildBarrel(s));
            _rodMeshes[i] = GetMesh(graphics, (spec, "rod"), spec, static s => ExcavatorMeshes.BuildRod(s));
        }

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
            handle = graphics.CreateMesh(build(source));
            _meshes.Add(key, handle);
        }

        return handle;
    }
}
