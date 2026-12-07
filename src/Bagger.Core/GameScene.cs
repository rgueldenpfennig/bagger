using System.Numerics;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Simulation;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// The playable scene: a 64 m × 64 m checkered ground plane with the excavator the player drives and operates
/// through the <see cref="KeyMap"/>, seen by a chase or cab camera. The excavator cannot leave the plane. It can be
/// respawned with another configuration from the <see cref="PartsCatalog"/>, and its tool can be changed in place.
/// The excavator is an entity of the scene's <see cref="World"/>, whose systems update it every tick: player input,
/// then the machine, then the camera (see <see cref="SystemPhase"/>).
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
    private readonly PlayerInputSystem _input;
    private IGraphicsDevice? _meshOwner;
    private int _groundMesh;

    /// <summary>Creates the scene with the catalog's default configuration spawned.</summary>
    /// <param name="catalog">Parts to choose from; defaults to <see cref="PartsCatalog.Default"/>.</param>
    /// <param name="keyMap">Which keys control the excavator; defaults to <see cref="KeyMap.Default"/>.</param>
    public GameScene(PartsCatalog? catalog = null, KeyMap? keyMap = null)
    {
        Catalog = catalog ?? PartsCatalog.Default;
        KeyMap = keyMap ?? KeyMap.Default;
        Excavator = Spawn(Catalog.Build(Catalog.DefaultSelection));
        CameraRig = new ExcavatorCamera(Excavator);
        _input = new PlayerInputSystem(KeyMap);
        World.AddSystem(_input);
        World.AddSystem(new MachineSystem(this));
        World.AddSystem(new CameraSystem(this));
    }

    /// <summary>The entities, systems and game events of the scene.</summary>
    public World World { get; } = new();

    /// <summary>The current excavator's entity id; a respawn gives the new excavator a new id.</summary>
    public EntityId MachineId { get; private set; }

    /// <summary>Where every excavator spawns: the origin, facing +X.</summary>
    public static VehiclePose SpawnPose { get; } = new(Vector3.Zero, 0f);

    /// <summary>The ground the excavator may drive on: the whole plane.</summary>
    public static PlayArea PlayArea { get; } = new(GroundSize);

    /// <summary>Which keys control the excavator.</summary>
    public KeyMap KeyMap { get; }

    /// <summary>The parts the garage offers.</summary>
    public PartsCatalog Catalog { get; }

    /// <summary>The current excavator (the entity <see cref="MachineId"/> of the <see cref="World"/>).</summary>
    public Excavator Excavator { get; private set; }

    /// <summary>Number of excavators spawned so far: 1 at start, +1 per respawn.</summary>
    public int SpawnCount { get; private set; }

    /// <summary>The current configuration as catalog ids.</summary>
    public ExcavatorSelection Selection => new(Excavator.Definition.Undercarriage.Id, Excavator.Definition.Tool.Id);

    /// <summary>The tools on the catalog that fit the current machine's quick coupler, in catalog order.</summary>
    public IReadOnlyList<ITool> InstalledTools =>
        [.. Catalog.Tools.Where(tool => string.Equals(tool.CouplerClass, Excavator.Definition.Stick.CouplerClass, StringComparison.Ordinal))];

    /// <summary>The chase and cab cameras following the excavator.</summary>
    public ExcavatorCamera CameraRig { get; }

    /// <summary>The active camera.</summary>
    public Camera Camera => CameraRig.Camera;

    /// <summary>The active camera view.</summary>
    public CameraMode CameraMode => CameraRig.Mode;

    /// <summary>Sun from the upper left front (behind the camera), plus ambient light so shaded faces stay readable.</summary>
    public SceneLighting Lighting { get; } = new(
        lightDirection: new Vector3(-0.5f, -1f, 0.4f),
        lightColor: new Vector3(0.65f),
        ambientColor: new Vector3(0.35f));

    /// <summary>
    /// Replaces the excavator with a new one built from <paramref name="selection"/>, at the spawn point with
    /// default joint angles, and raises <see cref="MachineSpawned"/>. An invalid selection keeps the current excavator
    /// and returns the reasons.
    /// </summary>
    public bool TryRespawn(ExcavatorSelection selection, out IReadOnlyList<DefinitionError> errors)
    {
        if (!Catalog.TryBuild(selection, out var definition, out errors))
        {
            return false;
        }

        World.Despawn(MachineId);
        Excavator = Spawn(definition);
        CameraRig.Snap(Excavator);
        return true;
    }

    /// <summary>
    /// Swaps in the next of the <see cref="InstalledTools"/> without a respawn and raises <see cref="ToolChanged"/>.
    /// Ignored (returns false) while a joint is moving, or when there is no other tool.
    /// </summary>
    public bool TryCycleTool()
    {
        var tools = InstalledTools;
        if (Excavator.IsJointMoving || tools.Count < 2)
        {
            return false;
        }

        // A tool that is not in the catalog (index −1) is replaced by the first one.
        var current = Excavator.Definition.Tool;
        var index = -1;
        for (var i = 0; i < tools.Count && index < 0; i++)
        {
            index = ReferenceEquals(tools[i], current) ? i : -1;
        }

        var tool = tools[(index + 1) % tools.Count];
        Excavator.ChangeTool(tool);
        World.Events.Publish(new ToolChanged(MachineId, tool.Id));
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
            SpawnCount)
        {
            Speed = excavator.Drive.Speed,
            Velocity = Point3.From(excavator.Velocity),
        };
    }

    /// <summary>Advances one step: the <see cref="World"/> reads <paramref name="input"/> through the <see cref="KeyMap"/>.</summary>
    public void Update(GameTime time, InputState input)
    {
        _input.SetKeys(input);
        World.Update(time);
    }

    /// <summary>
    /// Advances one step under device-neutral <paramref name="controls"/>: the <see cref="World"/> runs its systems
    /// (tool change and the excavator's motion, then the camera toggle and follow) and delivers the tick's events.
    /// </summary>
    public void Update(GameTime time, in ControlInput controls)
    {
        _input.SetControls(controls);
        World.Update(time);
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

    // Adds a new excavator entity at the spawn point and announces it.
    private Excavator Spawn(ExcavatorDefinition definition)
    {
        var excavator = new Excavator(definition, SpawnPose);
        MachineId = World.Spawn(excavator);
        SpawnCount++;
        World.Events.Publish(new MachineSpawned(MachineId, definition.Undercarriage.Id, definition.Tool.Id));
        return excavator;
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
