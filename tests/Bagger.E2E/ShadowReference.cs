using System.Numerics;
using Bagger.Core;
using Bagger.Core.Excavators;
using Bagger.Core.Graphics;
using Bagger.Core.Soil;

namespace Bagger.E2E;

/// <summary>
/// The expected sun shadow on flat ground, computed on the CPU: rebuilds the excavator of an engine state in-process
/// (Bagger.Core) and ray-casts its triangles toward the sun and toward the camera. Browser tests compare canvas pixels
/// with it.
/// </summary>
internal sealed class ShadowReference
{
    private readonly List<Part> _parts = [];
    private readonly Matrix4x4 _viewProjection;
    private readonly Vector3 _eye;
    private readonly int _width;
    private readonly int _height;

    private ShadowReference(EngineState state)
    {
        var snapshot = state.Excavator ?? throw new InvalidOperationException("The state has no excavator.");
        var camera = state.Camera ?? throw new InvalidOperationException("The state has no camera.");
        var definition = PartsCatalog.Default.Build(new ExcavatorSelection(snapshot.Undercarriage, snapshot.Tool));
        Excavator = new Excavator(definition, new VehiclePose(ToVector(snapshot.Position), snapshot.Heading) { Pitch = snapshot.Pitch, Roll = snapshot.Roll })
        {
            Joints = new JointAngles(snapshot.Joints.Swing, snapshot.Joints.Boom, snapshot.Joints.Stick, snapshot.Joints.Tool),
        };

        var capture = new MeshCapture();
        var batch = new InstanceBatch();
        var renderer = new ExcavatorRenderer();
        renderer.AddInstances(capture, batch, Excavator);
        for (var i = 0; i < batch.Count; i++)
        {
            _parts.Add(Part.Place(capture.Meshes[batch.MeshHandles[i]], batch.GetModelMatrix(i)));
        }

        Lighting = new GameScene().Lighting;
        ToSun = -Lighting.LightDirection;
        Pass = ShadowProjection.Fit(Lighting.LightDirection, renderer.Bounds.Min, renderer.Bounds.Max, ShadowSettings.Default);
        _eye = ToVector(camera.Position);
        var view = new Camera(_eye, ToVector(camera.Target), camera.FieldOfViewY, camera.NearPlane, camera.FarPlane);
        _viewProjection = view.ViewMatrix * view.GetProjectionMatrix(Camera.AspectRatio(state.Width, state.Height));
        _width = state.Width;
        _height = state.Height;
    }

    /// <summary>The excavator as the state describes it.</summary>
    public Excavator Excavator { get; }

    /// <summary>The scene's lighting.</summary>
    public SceneLighting Lighting { get; }

    /// <summary>The shadow map the game fits around this excavator (with the default settings).</summary>
    public ShadowPass Pass { get; }

    /// <summary>Unit vector from the ground toward the sun.</summary>
    public Vector3 ToSun { get; }

    /// <summary>Untouched flat soil in full sunlight, as RGBA bytes.</summary>
    public int[] LitGrass => Bytes(SoilColors.Grass * Lighting.Shade(Vector3.UnitY, lit: 1));

    /// <summary>Untouched flat soil in full shadow (ambient light only), as RGBA bytes.</summary>
    public int[] ShadowedGrass => Bytes(SoilColors.Grass * Lighting.Shade(Vector3.UnitY, lit: 0));

    /// <summary>
    /// A flat face of <paramref name="color"/> with world normal <paramref name="normal"/>, in the sun or in the shadow,
    /// as RGBA bytes (<see cref="SceneLighting.Shade(Vector3, float)"/>).
    /// </summary>
    public int[] Shaded(Vector3 color, Vector3 normal, bool lit) => Bytes(color * Lighting.Shade(normal, lit ? 1 : 0));

    /// <summary>Rebuilds the excavator and camera of <paramref name="state"/>.</summary>
    public static ShadowReference From(EngineState state) => new(state);

    /// <summary>Whether a part of the excavator blocks the sun at <paramref name="point"/>.</summary>
    public bool IsShadowed(Vector3 point) => Hits(point + (ToSun * 1e-3f), ToSun, float.MaxValue);

    /// <summary>
    /// How far toward the sun the shadow map's stored depth lies above <paramref name="point"/>: the distance to the
    /// excavator's back face (seen from the sun) nearest to the sun, which the depth pass keeps; 0 where nothing casts.
    /// A depth bias larger than this would light the point (peter-panning).
    /// </summary>
    public float CasterGap(Vector3 point)
    {
        var gap = 0f;
        foreach (var part in _parts)
        {
            gap = MathF.Max(gap, part.FarthestBackFace(point + (ToSun * 1e-3f), ToSun));
        }

        return gap;
    }

    /// <summary>Whether the camera sees <paramref name="point"/> (no part of the excavator in front of it) on the canvas.</summary>
    public bool IsVisible(Vector3 point) =>
        ToScreen(point) is { X: > 0.01 and < 0.99, Y: > 0.01 and < 0.99 } && !Hits(_eye, point - _eye, 1 - 1e-4f);

    /// <summary>
    /// Whether <paramref name="point"/> and eight points around it at <paramref name="radius"/> are all visible and
    /// all shadowed (or all lit): the pixel lies clearly inside (or outside) the shadow, away from soft edges.
    /// </summary>
    public bool IsClearly(Vector3 point, bool shadowed, float radius)
    {
        for (var k = -1; k < 8; k++)
        {
            var angle = k * MathF.PI / 4;
            var probe = k < 0 ? point : point + new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius);
            if (!IsVisible(probe) || IsShadowed(probe) != shadowed)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Where <paramref name="world"/> appears on the canvas, as fractions from the top-left corner.</summary>
    public (double X, double Y) ToScreen(Vector3 world)
    {
        var clip = Vector4.Transform(new Vector4(world, 1), _viewProjection);
        return ((clip.X / clip.W * 0.5) + 0.5, 0.5 - (clip.Y / clip.W * 0.5));
    }

    /// <summary>Canvas pixel (column, row from the top) of <paramref name="world"/>.</summary>
    public (int X, int Y) ToPixel(Vector3 world)
    {
        var (x, y) = ToScreen(world);
        return ((int)Math.Floor(x * _width), (int)Math.Floor(y * _height));
    }

    /// <summary>Ground points (y = 0) on a square grid around the excavator.</summary>
    public IEnumerable<Vector3> GroundGrid(float halfSize, float spacing)
    {
        var center = Excavator.Pose.Position;
        var steps = (int)(halfSize / spacing);
        for (var i = -steps; i <= steps; i++)
        {
            for (var j = -steps; j <= steps; j++)
            {
                yield return new Vector3(center.X + (i * spacing), 0, center.Z + (j * spacing));
            }
        }
    }

    /// <summary>
    /// Visible ground points of <see cref="GroundGrid"/> that are clearly in shadow or clearly lit (see
    /// <see cref="IsClearly"/>).
    /// </summary>
    public (List<Vector3> Shadowed, List<Vector3> Lit) ClassifyGround(float halfSize, float spacing, float radius)
    {
        var shadowed = new List<Vector3>();
        var lit = new List<Vector3>();
        foreach (var point in GroundGrid(halfSize, spacing))
        {
            if (!IsVisible(point))
            {
                continue;
            }

            var inShadow = IsShadowed(point);
            if (IsClearly(point, inShadow, radius))
            {
                (inShadow ? shadowed : lit).Add(point);
            }
        }

        return (shadowed, lit);
    }

    /// <summary>At most <paramref name="count"/> items spread evenly over <paramref name="items"/>.</summary>
    public static List<T> Spread<T>(IReadOnlyList<T> items, int count) =>
        items.Count <= count ? [.. items] : [.. Enumerable.Range(0, count).Select(i => items[i * items.Count / count])];

    /// <summary>Relative luminance of an RGBA pixel (Rec. 709 weights), 0..255.</summary>
    public static double Luminance(int[] pixel) => (0.2126 * pixel[0]) + (0.7152 * pixel[1]) + (0.0722 * pixel[2]);

    private bool Hits(Vector3 origin, Vector3 direction, float maxT)
    {
        foreach (var part in _parts)
        {
            if (part.Hits(origin, direction, maxT))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector3 ToVector(PointState point) => new(point.X, point.Y, point.Z);

    private static int[] Bytes(Vector3 color) =>
        [(int)Math.Round(color.X * 255), (int)Math.Round(color.Y * 255), (int)Math.Round(color.Z * 255), 255];

    // One placed mesh: world-space triangles and their bounding box, which most rays miss.
    private sealed record Part(Vector3[] Corners, Vector3 Min, Vector3 Max)
    {
        public static Part Place(Mesh mesh, Matrix4x4 model)
        {
            var indices = mesh.Indices;
            var corners = new Vector3[indices.Length];
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (var i = 0; i < indices.Length; i++)
            {
                corners[i] = Vector3.Transform(mesh.GetPosition(indices[i]), model);
                min = Vector3.Min(min, corners[i]);
                max = Vector3.Max(max, corners[i]);
            }

            return new Part(corners, min, max);
        }

        public bool Hits(Vector3 origin, Vector3 direction, float maxT)
        {
            if (!HitsBox(origin, direction, maxT))
            {
                return false;
            }

            for (var i = 0; i < Corners.Length; i += 3)
            {
                if (HitsTriangle(origin, direction, maxT, Corners[i], Corners[i + 1], Corners[i + 2]))
                {
                    return true;
                }
            }

            return false;
        }

        // Distance along the ray to the farthest triangle the ray leaves through (its outside faces the ray's origin).
        public float FarthestBackFace(Vector3 origin, Vector3 direction)
        {
            var farthest = 0f;
            if (!HitsBox(origin, direction, float.MaxValue))
            {
                return farthest;
            }

            for (var i = 0; i < Corners.Length; i += 3)
            {
                var (a, b, c) = (Corners[i], Corners[i + 1], Corners[i + 2]);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), direction) < 0 && Intersect(origin, direction, a, b, c) is { } t)
                {
                    farthest = MathF.Max(farthest, t);
                }
            }

            return farthest;
        }

        private bool HitsBox(Vector3 origin, Vector3 direction, float maxT)
        {
            var inverse = Vector3.One / direction;
            var t1 = (Min - origin) * inverse;
            var t2 = (Max - origin) * inverse;
            var near = Vector3.Min(t1, t2);
            var far = Vector3.Max(t1, t2);
            var enter = MathF.Max(MathF.Max(near.X, near.Y), near.Z);
            var exit = MathF.Min(MathF.Min(far.X, far.Y), far.Z);
            return exit >= MathF.Max(enter, 0) && enter <= maxT;
        }

        private static bool HitsTriangle(Vector3 origin, Vector3 direction, float maxT, Vector3 a, Vector3 b, Vector3 c) =>
            Intersect(origin, direction, a, b, c) is { } t && t < maxT;

        // Möller–Trumbore, both sides: the distance along the ray in units of direction, or null.
        private static float? Intersect(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
        {
            var edge1 = b - a;
            var edge2 = c - a;
            var p = Vector3.Cross(direction, edge2);
            var determinant = Vector3.Dot(edge1, p);
            if (MathF.Abs(determinant) < 1e-12f)
            {
                return null;
            }

            var inverse = 1 / determinant;
            var s = origin - a;
            var u = Vector3.Dot(s, p) * inverse;
            if (u is < 0 or > 1)
            {
                return null;
            }

            var q = Vector3.Cross(s, edge1);
            var v = Vector3.Dot(direction, q) * inverse;
            if (v < 0 || u + v > 1)
            {
                return null;
            }

            var t = Vector3.Dot(edge2, q) * inverse;
            return t > 0 ? t : null;
        }
    }

    // Keeps the meshes ExcavatorRenderer builds, so their triangles can be placed like the batch places them.
    private sealed class MeshCapture : IGraphicsDevice
    {
        public Dictionary<int, Mesh> Meshes { get; } = [];

        public int Width => 1;

        public int Height => 1;

        public RenderStats LastFrameStats => default;

        public double PixelRatio { get; set; } = 1;

        public void Clear(Vector4 color)
        {
        }

        public int CreateMesh(Mesh mesh)
        {
            Meshes.Add(Meshes.Count + 1, mesh);
            return Meshes.Count;
        }

        public void UpdateMesh(int handle, Mesh mesh) => Meshes[handle] = mesh;

        public void DeleteMesh(int handle) => Meshes.Remove(handle);

        public void BeginFrame(in Matrix4x4 view, in Matrix4x4 projection, in SceneLighting lighting)
        {
        }

        public void DrawShadowCasters(in ShadowPass pass, InstanceBatch casters)
        {
        }

        public void DrawInstances(InstanceBatch batch)
        {
        }
    }
}
