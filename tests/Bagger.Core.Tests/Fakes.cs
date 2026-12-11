using System.Numerics;
using Bagger.Core.Audio;
using Bagger.Core.Graphics;
using Bagger.Core.Input;
using Bagger.Core.Timing;

namespace Bagger.Core.Tests;

internal sealed class FakeGraphicsDevice(int width = 640, int height = 480) : IGraphicsDevice
{
    private readonly MeshRegistry _meshes = new();

    public int Width { get; set; } = width;

    public int Height { get; set; } = height;

    public double PixelRatio { get; set; } = 1;

    public RenderStats LastFrameStats { get; set; }

    /// <summary>Every call in order, e.g. "Clear", "CreateMesh", "BeginFrame", "DrawInstances".</summary>
    public List<string> Calls { get; } = [];

    public List<Vector4> Clears { get; } = [];

    public Dictionary<int, Mesh> Meshes { get; } = [];

    public List<int> DeletedMeshes { get; } = [];

    public List<(Matrix4x4 View, Matrix4x4 Projection, SceneLighting Lighting)> Frames { get; } = [];

    public List<(int[] Meshes, Matrix4x4[] Models)> Draws { get; } = [];

    public void Clear(Vector4 color)
    {
        Calls.Add(nameof(Clear));
        Clears.Add(color);
    }

    public int CreateMesh(Mesh mesh)
    {
        Calls.Add(nameof(CreateMesh));
        var handle = _meshes.Add(mesh);
        Meshes.Add(handle, mesh);
        return handle;
    }

    /// <summary>Handles passed to <see cref="UpdateMesh"/>, in call order.</summary>
    public List<int> UpdatedMeshes { get; } = [];

    public void UpdateMesh(int handle, Mesh mesh)
    {
        Calls.Add(nameof(UpdateMesh));
        _meshes.Replace(handle, mesh);
        Meshes[handle] = mesh;
        UpdatedMeshes.Add(handle);
    }

    public void DeleteMesh(int handle)
    {
        Calls.Add(nameof(DeleteMesh));
        if (_meshes.Remove(handle))
        {
            Meshes.Remove(handle);
            DeletedMeshes.Add(handle);
        }
    }

    public void BeginFrame(in Matrix4x4 view, in Matrix4x4 projection, in SceneLighting lighting)
    {
        Calls.Add(nameof(BeginFrame));
        LastFrameStats = default;
        Frames.Add((view, projection, lighting));
    }

    /// <summary>Every shadow pass in call order: the pass and the casters' meshes and model matrices.</summary>
    public List<(ShadowPass Pass, int[] Meshes, Matrix4x4[] Models)> ShadowPasses { get; } = [];

    public void DrawShadowCasters(in ShadowPass pass, InstanceBatch casters)
    {
        Calls.Add(nameof(DrawShadowCasters));
        LastFrameStats += _meshes.Measure(casters);
        var models = new Matrix4x4[casters.Count];
        for (var i = 0; i < models.Length; i++)
        {
            models[i] = casters.GetModelMatrix(i);
        }

        ShadowPasses.Add((pass, casters.MeshHandles.ToArray(), models));
    }

    public void DrawInstances(InstanceBatch batch)
    {
        Calls.Add(nameof(DrawInstances));
        LastFrameStats += _meshes.Measure(batch);
        var models = new Matrix4x4[batch.Count];
        for (var i = 0; i < models.Length; i++)
        {
            models[i] = batch.GetModelMatrix(i);
        }

        Draws.Add((batch.MeshHandles.ToArray(), models));
    }
}

internal sealed class RecordingGame : IGame
{
    public List<(GameTime Time, ActionFrame Input)> Updates { get; } = [];

    public List<double> Renders { get; } = [];

    public void Update(GameTime time, in ActionFrame actions) => Updates.Add((time, actions));

    public void Render(IGraphicsDevice graphics, double alpha) => Renders.Add(alpha);
}

internal sealed class FakeAudioDevice(AudioState state = AudioState.Running) : IAudioDevice
{
    public AudioState State { get; set; } = state;

    /// <summary>Level returned by every <see cref="Submit"/>.</summary>
    public double Level { get; set; }

    public List<SoundClip> LoadedClips { get; } = [];

    /// <summary>The voices of every <see cref="Submit"/> call, in call order.</summary>
    public List<(int ClipId, float Gain, float Pitch)[]> Submits { get; } = [];

    /// <summary>The loops of every <see cref="Submit"/> call, in call order.</summary>
    public List<(int ClipId, float Gain, float Pitch)[]> LoopSubmits { get; } = [];

    /// <summary>The master and effects gain of every <see cref="Submit"/> call, in call order.</summary>
    public List<(float Master, float Effects)> Gains { get; } = [];

    public IEnumerable<int> PlayedClips => Submits.SelectMany(voices => voices.Select(voice => voice.ClipId));

    public void LoadClip(SoundClip clip) => LoadedClips.Add(clip);

    public double Submit(AudioBatch batch)
    {
        var voices = new (int, float, float)[batch.Count];
        for (var i = 0; i < voices.Length; i++)
        {
            voices[i] = batch[i];
        }

        Submits.Add(voices);
        var loops = new (int, float, float)[batch.LoopCount];
        for (var i = 0; i < loops.Length; i++)
        {
            loops[i] = batch.GetLoop(i);
        }

        LoopSubmits.Add(loops);
        Gains.Add((batch.MasterGain, batch.EffectsGain));
        return Level;
    }
}

internal sealed class FakeDisplay : IDisplay
{
    /// <summary>"request" and "exit", in call order.</summary>
    public List<string> Calls { get; } = [];

    public void RequestFullscreen() => Calls.Add("request");

    public void ExitFullscreen() => Calls.Add("exit");
}
