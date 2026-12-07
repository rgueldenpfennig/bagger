using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// The playable scene: a 64 m × 64 m checkered ground plane with the excavator standing at the spawn point,
/// seen by a fixed camera from the front left. The excavator can be respawned with another configuration from
/// the <see cref="PartsCatalog"/>. No controls yet (#4).
/// </summary>
public sealed class GameScene : IGame
{
    /// <summary>Edge length of the square ground plane in meters.</summary>
    public const int GroundSize = 64;

    /// <summary>Edge length of one checker cell on the ground in meters.</summary>
    public const float GroundCellSize = 1f;

    /// <summary>Sky (clear) color.</summary>
    public static readonly Vector4 SkyColor = new(0.53f, 0.71f, 0.88f, 1f);

    /// <summary>Ground checker color of cells where x + z is even.</summary>
    public static readonly Vector3 GroundColorA = new(0.55f, 0.47f, 0.33f);

    /// <summary>Ground checker color of cells where x + z is odd (subtly darker).</summary>
    public static readonly Vector3 GroundColorB = new(0.5f, 0.42f, 0.29f);

    private readonly InstanceBatch _batch = new(32);
    private readonly ExcavatorRenderer _renderer = new();
    private IGraphicsDevice? _meshOwner;
    private int _groundMesh;

    /// <summary>Creates the scene with the catalog's default configuration spawned.</summary>
    /// <param name="catalog">Parts to choose from; defaults to <see cref="PartsCatalog.Default"/>.</param>
    public GameScene(PartsCatalog? catalog = null)
    {
        Catalog = catalog ?? PartsCatalog.Default;
        Excavator = new Excavator(Catalog.Build(Catalog.DefaultSelection), SpawnPose);
        SpawnCount = 1;
    }

    /// <summary>Where every excavator spawns: the origin, facing +X.</summary>
    public static VehiclePose SpawnPose { get; } = new(Vector3.Zero, 0f);

    /// <summary>The parts the garage offers.</summary>
    public PartsCatalog Catalog { get; }

    /// <summary>The current excavator.</summary>
    public Excavator Excavator { get; private set; }

    /// <summary>Number of excavators spawned so far: 1 at start, +1 per respawn.</summary>
    public int SpawnCount { get; private set; }

    /// <summary>The current configuration as catalog ids.</summary>
    public ExcavatorSelection Selection => new(Excavator.Definition.Undercarriage.Id, Excavator.Definition.Tool.Id);

    /// <summary>The fixed camera: elevated, front left of the excavator, framing it with its arm.</summary>
    public Camera Camera { get; } = new(
        Position: new Vector3(9f, 6f, -9.5f),
        Target: new Vector3(1.5f, 1.8f, 0f),
        FieldOfViewY: 50f * MathF.PI / 180f,
        NearPlane: 0.1f,
        FarPlane: 200f);

    /// <summary>Sun from the upper left front (behind the camera), plus ambient light so shaded faces stay readable.</summary>
    public SceneLighting Lighting { get; } = new(
        lightDirection: new Vector3(-0.5f, -1f, 0.4f),
        lightColor: new Vector3(0.65f),
        ambientColor: new Vector3(0.35f));

    /// <summary>
    /// Replaces the excavator with a new one built from <paramref name="selection"/>, at the spawn point with
    /// default joint angles. An invalid selection keeps the current excavator and returns the reasons.
    /// </summary>
    public bool TryRespawn(ExcavatorSelection selection, out IReadOnlyList<DefinitionError> errors)
    {
        if (!Catalog.TryBuild(selection, out var definition, out errors))
        {
            return false;
        }

        Excavator = new Excavator(definition, SpawnPose);
        SpawnCount++;
        return true;
    }

    /// <summary>The excavator's configuration, pose, joints and tool tip for tests and debugging.</summary>
    public ExcavatorSnapshot Snapshot()
    {
        var excavator = Excavator;
        return new(
            excavator.Definition.Undercarriage.Id,
            excavator.Definition.Tool.Id,
            Point3.From(excavator.Pose.Position),
            excavator.Pose.Heading,
            excavator.Joints,
            Point3.From(excavator.ToolTip),
            SpawnCount);
    }

    /// <inheritdoc />
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "IGame member; gameplay arrives with the controls (#4).")]
    public void Update(GameTime time, InputState input)
    {
    }

    /// <inheritdoc />
    public void Render(IGraphicsDevice graphics, double alpha)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        if (!ReferenceEquals(_meshOwner, graphics))
        {
            _groundMesh = graphics.CreateMesh(CreateGroundMesh());
            _meshOwner = graphics;
        }

        graphics.Clear(SkyColor);
        var aspect = Camera.AspectRatio(graphics.Width, graphics.Height);
        graphics.BeginFrame(Camera.ViewMatrix, Camera.GetProjectionMatrix(aspect), Lighting);

        _batch.Clear();
        _batch.Add(_groundMesh, Matrix4x4.Identity);
        _renderer.AddInstances(graphics, _batch, Excavator);
        _batch.SortByMesh();
        graphics.DrawInstances(_batch);
    }

    /// <summary>The ground: one upward-facing quad per checker cell, centered on the origin at y = 0.</summary>
    internal static Mesh CreateGroundMesh()
    {
        var builder = new MeshBuilder();
        var cells = (int)(GroundSize / GroundCellSize);
        var origin = -GroundSize / 2f;
        for (var x = 0; x < cells; x++)
        {
            for (var z = 0; z < cells; z++)
            {
                var x0 = origin + (x * GroundCellSize);
                var z0 = origin + (z * GroundCellSize);
                var x1 = x0 + GroundCellSize;
                var z1 = z0 + GroundCellSize;
                var color = ((x + z) & 1) == 0 ? GroundColorA : GroundColorB;
                builder.AddQuad(new(x0, 0, z0), new(x0, 0, z1), new(x1, 0, z1), new(x1, 0, z0), color);
            }
        }

        return builder.Build();
    }
}
