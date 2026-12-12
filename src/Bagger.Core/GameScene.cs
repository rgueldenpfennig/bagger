using System.Numerics;
using Bagger.Core.Audio;
using Bagger.Core.Diagnostics;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Simulation;
using Bagger.Core.Soil;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// The playable scene: 64 m × 64 m of deformable soil (<see cref="Soil"/>) with the excavator the player drives and
/// operates through device-neutral actions (keyboard, gamepad), seen by a chase or cab camera. The excavator sits on the soil's surface
/// and cannot leave it. It can be respawned with another configuration from the <see cref="PartsCatalog"/>, and its
/// tool can be changed in place.
/// The excavator is an entity of the scene's <see cref="World"/>, whose systems update it every tick: player input,
/// then the machine, then its tool digging and the soil settling, then the camera and the machine's sound (see
/// <see cref="SystemPhase"/>).
/// </summary>
public sealed class GameScene : IGame
{
    /// <summary>Edge length of the square of soil in meters.</summary>
    public const int GroundSize = 64;

    /// <summary>How many units of settling work (<see cref="ISoilVolume.Settle"/>) the soil may do per tick.</summary>
    public const int SettleBudget = 4;

    /// <summary>The sky behind the scene, specified in sRGB; its <see cref="SrgbColor.Linear"/> value is its radiance.</summary>
    public static readonly SrgbColor SkyColor = new(0.53f, 0.71f, 0.88f);

    /// <summary>
    /// What the canvas is cleared to: the sky's radiance through the same tone map and sRGB encoding as lit surfaces
    /// (<see cref="ColorPipeline.ToDisplay(Vector4)"/>), so the background matches them.
    /// </summary>
    public static readonly Vector4 ClearColor = ColorPipeline.ToDisplay(new Vector4(SkyColor.Linear, 1f));

    private readonly InstanceBatch _batch = new(32);
    private readonly InstanceBatch _casters = new(16);
    private readonly ExcavatorRenderer _renderer = new();
    private SoilRenderer _soilRenderer;
    private readonly PlayerInputSystem _input;

    /// <summary>Creates the scene with the catalog's default configuration spawned.</summary>
    /// <param name="catalog">Parts to choose from; defaults to <see cref="PartsCatalog.Default"/>.</param>
    /// <param name="keyMap">Which keys control the excavator; defaults to <see cref="KeyMap.Default"/>.</param>
    /// <param name="soil">The ground; defaults to the <see cref="TestTerrain.Flat"/> level (see <see cref="LoadLevel"/>).</param>
    /// <param name="mesher">Meshes <paramref name="soil"/>; may be left out for a <see cref="HeightfieldSoil"/>.</param>
    public GameScene(PartsCatalog? catalog = null, KeyMap? keyMap = null, ISoilVolume? soil = null, ISoilMesher? mesher = null)
    {
        Catalog = catalog ?? PartsCatalog.Default;
        KeyMap = keyMap ?? KeyMap.Default;
        Level = soil is null ? TestTerrain.Flat : null;
        Soil = soil ?? TestTerrains.Create(TestTerrain.Flat);
        mesher ??= Soil is HeightfieldSoil heightfield
            ? new HeightfieldMesher(heightfield)
            : throw new ArgumentException("A soil other than a heightfield needs a mesher.", nameof(mesher));
        _soilRenderer = new SoilRenderer(Soil, mesher);
        Excavator = Spawn(Catalog.Build(Catalog.DefaultSelection));
        CameraRig = new ExcavatorCamera(Excavator);
        _input = new PlayerInputSystem();
        World.AddSystem(_input);
        World.AddSystem(new MachineSystem(this));
        World.AddSystem(new DiggingSystem(this));
        World.AddSystem(new SettlingSystem(this));
        World.AddSystem(new CameraSystem(this));
        World.AddSystem(new MachineAudioSystem(this));
        World.Events.Subscribe<JointLimitReached>(OnJointLimitReached);
        World.Events.Subscribe<ToolChanged>(OnToolChanged);
    }

    /// <summary>The entities, systems and game events of the scene.</summary>
    public World World { get; } = new();

    /// <summary>What the current excavator sounds like; the shell turns it into voices every frame.</summary>
    public MachineAudio MachineAudio { get; } = new();

    /// <summary>The current excavator's entity id; a respawn gives the new excavator a new id.</summary>
    public EntityId MachineId { get; private set; }

    /// <summary>Where every excavator spawns: the origin, facing +X.</summary>
    public static VehiclePose SpawnPose { get; } = new(Vector3.Zero, 0f);

    /// <summary>The ground the excavator may drive on: the whole square of soil.</summary>
    public static PlayArea PlayArea { get; } = new(GroundSize);

    /// <summary>Which keys control the excavator.</summary>
    public KeyMap KeyMap { get; }

    /// <summary>The ground: soil the excavator stands on and (later) digs.</summary>
    public ISoilVolume Soil { get; private set; }

    /// <summary>The loaded level, or null when the scene was given its own soil.</summary>
    public TestTerrain? Level { get; private set; }

    /// <summary>Soil chunk meshes built in the last rendered frame (all of them in the first frame).</summary>
    public int ChunksRebuiltLastFrame => _soilRenderer.ChunksRebuiltLastFrame;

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

    /// <summary>
    /// Sun from the upper left front (behind the camera), plus hemispheric ambient light so shaded faces stay
    /// readable: a cool sky from above and a darker, warm bounce from the soil below, so faces turned away from
    /// the sun still differ by orientation. Settable, e.g. for a later day and night cycle; it stays a plain input,
    /// so the sun's direction (and with it the shadow) is deterministic. Intensities are linear: the shader lights in
    /// linear RGB, then tone-maps and encodes to sRGB (<see cref="ColorPipeline"/>).
    /// </summary>
    public SceneLighting Lighting { get; set; } = new(
        lightDirection: new Vector3(-0.5f, -1f, 0.4f),
        lightColor: new Vector3(0.85f),
        skyColor: new Vector3(0.17f, 0.18f, 0.21f),
        groundColor: new Vector3(0.06f, 0.05f, 0.035f));

    /// <summary>
    /// How the sun's shadow map is rendered (<see cref="ShadowSettings.Default"/>: on, 1024 × 1024). The excavator
    /// casts the shadow; it falls on the soil and on the excavator itself.
    /// </summary>
    public ShadowSettings Shadows { get; set; } = ShadowSettings.Default;

    /// <summary>The shadow map of the last rendered frame, fitted around the excavator; null when shadows are off.</summary>
    public ShadowPass? LastShadowPass { get; private set; }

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
    /// Replaces the soil with a fresh one of <paramref name="level"/> and respawns the excavator in its current
    /// configuration at the spawn point (see <see cref="TryRespawn"/>). The old soil's meshes are deleted.
    /// </summary>
    public void LoadLevel(TestTerrain level)
    {
        var soil = TestTerrains.Create(level);
        _soilRenderer.Release();
        _soilRenderer = new SoilRenderer(soil, new HeightfieldMesher(soil));
        Soil = soil;
        Level = level;
        World.Despawn(MachineId);
        Excavator = Spawn(Excavator.Definition);
        CameraRig.Snap(Excavator);
    }

    /// <summary>
    /// Swaps in the next of the <see cref="InstalledTools"/> without a respawn and raises <see cref="ToolChanged"/>.
    /// Ignored (returns false) while a joint is moving, while the tool holds soil, or when there is no other tool.
    /// </summary>
    public bool TryCycleTool()
    {
        var tools = InstalledTools;
        if (Excavator.IsJointMoving || Excavator.IsHoldingSoil || tools.Count < 2)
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
            Pitch = excavator.Pose.Pitch,
            Roll = excavator.Pose.Roll,
        };
    }

    /// <summary>Advances one step under the keys of <paramref name="input"/>, read through the <see cref="KeyMap"/>.</summary>
    public void Update(GameTime time, InputState input) => Update(time, KeyMap.Read(input));

    /// <summary>Advances one step under the device-neutral <paramref name="actions"/> (see <see cref="Update(GameTime, in ControlInput)"/>).</summary>
    public void Update(GameTime time, in ActionFrame actions) => Update(time, actions.Controls);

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
        graphics.Clear(ClearColor);
        var aspect = Camera.AspectRatio(graphics.Width, graphics.Height);
        graphics.BeginFrame(Camera.ViewMatrix, Camera.GetProjectionMatrix(aspect), Lighting);

        // The soil is meshed first, so its chunks keep the lowest mesh handles.
        _batch.Clear();
        _soilRenderer.AddInstances(graphics, _batch);
        _casters.Clear();
        _renderer.AddInstances(graphics, _casters, Excavator);

        // Only the excavator casts shadows (soil does not yet); the soil and the excavator receive them.
        LastShadowPass = null;
        if (Shadows.Enabled)
        {
            var bounds = _renderer.Bounds;
            var pass = ShadowProjection.Fit(Lighting.LightDirection, bounds.Min, bounds.Max, Shadows);
            graphics.DrawShadowCasters(pass, _casters);
            LastShadowPass = pass;
        }

        _batch.AddRange(_casters);
        _batch.SortByMesh();
        graphics.DrawInstances(_batch);
    }

    private void OnJointLimitReached(in JointLimitReached limit)
    {
        if (limit.Machine == MachineId)
        {
            MachineAudio.OnJointLimitReached(limit.Joint, limit.IsMaximum);
        }
    }

    private void OnToolChanged(in ToolChanged change)
    {
        if (change.Machine == MachineId)
        {
            MachineAudio.OnToolChanged();
        }
    }

    // Adds a new excavator entity at the spawn point, standing on the soil, and announces it; its sound starts at idle.
    private Excavator Spawn(ExcavatorDefinition definition)
    {
        MachineAudio.Reset();
        var excavator = new Excavator(definition, SpawnPose);
        excavator.SettleOn(Soil);
        MachineId = World.Spawn(excavator);
        SpawnCount++;
        World.Events.Publish(new MachineSpawned(MachineId, definition.Undercarriage.Id, definition.Tool.Id));
        return excavator;
    }
}
