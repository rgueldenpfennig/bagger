using System.Numerics;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core;

/// <summary>
/// Static test scene for the rendering foundation: a 64 m × 64 m checkered ground plane and a 1 m
/// reference cube resting on it at the origin, seen by a fixed camera from an elevated, oblique angle.
/// No gameplay yet.
/// </summary>
public sealed class ReferenceScene : IGame
{
    /// <summary>Edge length of the square ground plane in meters.</summary>
    public const int GroundSize = 64;

    /// <summary>Edge length of one checker cell on the ground in meters.</summary>
    public const float GroundCellSize = 1f;

    /// <summary>Edge length of the reference cube in meters.</summary>
    public const float CubeSize = 1f;

    /// <summary>Sky (clear) color.</summary>
    public static readonly Vector4 SkyColor = new(0.53f, 0.71f, 0.88f, 1f);

    /// <summary>Color of the reference cube (construction orange).</summary>
    public static readonly Vector3 CubeColor = new(0.95f, 0.55f, 0.1f);

    /// <summary>Ground checker color of cells where x + z is even.</summary>
    public static readonly Vector3 GroundColorA = new(0.55f, 0.47f, 0.33f);

    /// <summary>Ground checker color of cells where x + z is odd (subtly darker).</summary>
    public static readonly Vector3 GroundColorB = new(0.5f, 0.42f, 0.29f);

    private readonly InstanceBatch _batch = new();
    private IGraphicsDevice? _meshOwner;
    private int _groundMesh;
    private int _cubeMesh;

    /// <summary>The fixed camera: elevated, front-right of the cube, looking at its center.</summary>
    public Camera Camera { get; } = new(
        Position: new Vector3(4f, 3.5f, 6f),
        Target: new Vector3(0f, CubeSize / 2, 0f),
        FieldOfViewY: 50f * MathF.PI / 180f,
        NearPlane: 0.1f,
        FarPlane: 200f);

    /// <summary>Sun from the upper right front, plus ambient light so shaded faces stay readable.</summary>
    public SceneLighting Lighting { get; } = new(
        lightDirection: new Vector3(-0.5f, -1f, -0.3f),
        lightColor: new Vector3(0.65f),
        ambientColor: new Vector3(0.35f));

    /// <summary>World transform of the reference cube (its mesh is centered on the origin).</summary>
    public static Matrix4x4 CubeTransform { get; } = Matrix4x4.CreateTranslation(0f, CubeSize / 2, 0f);

    /// <inheritdoc />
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
            _cubeMesh = graphics.CreateMesh(new MeshBuilder().AddBox(Vector3.Zero, new Vector3(CubeSize), CubeColor).Build());
            _meshOwner = graphics;
        }

        graphics.Clear(SkyColor);
        var aspect = Camera.AspectRatio(graphics.Width, graphics.Height);
        graphics.BeginFrame(Camera.ViewMatrix, Camera.GetProjectionMatrix(aspect), Lighting);

        _batch.Clear();
        _batch.Add(_groundMesh, Matrix4x4.Identity);
        _batch.Add(_cubeMesh, CubeTransform);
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
