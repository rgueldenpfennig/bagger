using System.Text.Json;
using Bagger.Core.Audio;

namespace Bagger.E2E;

/// <summary>
/// The sound lab (<c>tools/sound-lab</c>) must play exactly what the game plays: its sounds start from the C# values
/// and its port of <see cref="SoundSynth"/> renders the same samples.
/// </summary>
[TestClass]
public sealed class SoundLabTests : BrowserTest
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Every sound in <c>tools/sound-lab/sounds.js</c>, by its <c>csharp</c> id.</summary>
    private static readonly Dictionary<string, SynthParameters> CSharpSounds = new()
    {
        ["MenuSounds.Click"] = MenuSounds.Click,
        ["MachineSounds.Engine"] = MachineSounds.Engine,
        ["MachineSounds.Hydraulics"] = MachineSounds.Hydraulics,
        ["MachineSounds.Relief"] = MachineSounds.Relief,
        ["MachineSounds.Tracks"] = MachineSounds.Tracks,
        ["MachineSounds.Tyres"] = MachineSounds.Tyres,
        ["MachineSounds.ToolClunk"] = MachineSounds.ToolClunk,
    };

    private async Task OpenLabAsync()
    {
        var lab = Path.Combine(RepositoryRoot(), "tools", "sound-lab", "index.html");
        await Page.GotoAsync(new Uri(lab).AbsoluteUri);
        await Page.Locator("fieldset[data-sound]").First.WaitForAsync();
    }

    private async Task<LabSound[]> LabSoundsAsync() =>
        JsonSerializer.Deserialize<LabSound[]>(await Page.EvaluateAsync<string>("() => JSON.stringify(globalThis.LAB_SOUNDS)"), JsonOptions)
        ?? throw new InvalidOperationException("LAB_SOUNDS is missing.");

    [TestMethod]
    public async Task Lab_ListsExactlyTheMappedSounds()
    {
        await OpenLabAsync();

        var ids = (await LabSoundsAsync()).Select(sound => sound.CSharp).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(CSharpSounds.Keys.Order(StringComparer.Ordinal).ToArray(), ids, "sounds.js and the map in this test must list the same sounds.");
        Assert.HasCount(ids.Length, await Page.Locator("fieldset[data-sound]").AllAsync());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }

    [TestMethod]
    public async Task Lab_StartsFromTheCSharpValues()
    {
        await OpenLabAsync();

        foreach (var sound in await LabSoundsAsync())
        {
            var expected = CSharpSounds[sound.CSharp];
            var actual = sound.Params;
            var what = $"{sound.CSharp} in tools/sound-lab/sounds.js";
            Assert.AreEqual(expected.Waveform.ToString(), actual.Waveform, what);
            Assert.AreEqual(expected.Frequency, actual.Frequency, 1e-3f, what);
            Assert.AreEqual(expected.EndFrequency, actual.EndFrequency, 1e-3f, what);
            Assert.AreEqual(expected.Envelope.Attack, actual.Attack, 1e-6f, what);
            Assert.AreEqual(expected.Envelope.Hold, actual.Hold, 1e-6f, what);
            Assert.AreEqual(expected.Envelope.Release, actual.Release, 1e-6f, what);
            Assert.AreEqual(expected.Noise, actual.Noise, 1e-6f, what);
            Assert.AreEqual(expected.Gain, actual.Gain, 1e-6f, what);
            Assert.AreEqual(expected.Seed, actual.Seed, what);
            Assert.AreEqual(expected.Pulse, actual.Pulse, 1e-6f, what);
            Assert.AreEqual(expected.PulseDepth, actual.PulseDepth, 1e-6f, what);
            Assert.AreEqual(expected.LowPass, actual.LowPass, 1e-3f, what);
        }
    }

    [TestMethod]
    public async Task Lab_RendersTheSameSamplesAsSoundSynth()
    {
        await OpenLabAsync();

        foreach (var (id, parameters) in CSharpSounds)
        {
            // Every waveform, pulsed and filtered or not, so the port is checked beyond what the sounds use today.
            var pulsed = parameters with
            {
                Pulse = parameters.PulseDepth > 0 ? parameters.Pulse : 7.5f,
                PulseDepth = parameters.PulseDepth > 0 ? parameters.PulseDepth : 0.6f,
                LowPass = parameters.LowPass > 0 ? parameters.LowPass : 300,
            };
            foreach (var variant in Enum.GetValues<Waveform>().SelectMany(waveform => new[] { parameters with { Waveform = waveform }, pulsed with { Waveform = waveform } }))
            {
                var waveform = $"{variant.Waveform}{(variant.PulseDepth > 0 ? " pulsed" : string.Empty)}{(variant.LowPass > 0 ? " filtered" : string.Empty)}";
                var expected = SoundSynth.Render(variant);
                var json = await Page.EvaluateAsync<string>("p => JSON.stringify(Array.from(SoundSynth.render(p)))", ToLab(variant));
                var actual = JsonSerializer.Deserialize<float[]>(json) ?? [];

                Assert.HasCount(expected.Length, actual, $"{id} as {waveform}: length ");
                for (var i = 0; i < expected.Length; i++)
                {
                    Assert.AreEqual(expected[i], actual[i], 1e-6f, $"{id} as {waveform}: sample {i}");
                }
            }
        }
    }

    [TestMethod]
    public async Task Lab_WritesCSharpForEverySound()
    {
        await OpenLabAsync();

        var csharp = await Page.GetByTestId("csharp").TextContentAsync();

        StringAssert.Contains(csharp, "// MenuSounds.cs");
        StringAssert.Contains(
            csharp,
            "public static SynthParameters Click { get; } = new(Waveform.Triangle, 1_800, 1_700, new Envelope(0.001f, 0.004f, 0.03f), Noise: 0.05f, Gain: 0.1f, Seed: 1);");
        StringAssert.Contains(csharp, "// MachineSounds.cs");
        StringAssert.Contains(
            csharp,
            "public static SynthParameters Engine { get; } = new(Waveform.Triangle, 36, 36, new Envelope(0f, 1f, 0f), Noise: 0.45f, Gain: 1f, Seed: 2, Pulse: 18f, PulseDepth: 0.3f, LowPass: 180f);");
        foreach (var id in CSharpSounds.Keys)
        {
            StringAssert.Contains(csharp, $"public static SynthParameters {id.Split('.')[1]} {{ get; }}");
        }
    }

    // The field names of sounds.js (Playwright passes C# property names unchanged), as doubles: Playwright sends
    // boxed floats and uints as empty objects.
    private static Dictionary<string, object> ToLab(SynthParameters p) => new()
    {
        ["waveform"] = p.Waveform.ToString(),
        ["frequency"] = (double)p.Frequency,
        ["endFrequency"] = (double)p.EndFrequency,
        ["attack"] = (double)p.Envelope.Attack,
        ["hold"] = (double)p.Envelope.Hold,
        ["release"] = (double)p.Envelope.Release,
        ["noise"] = (double)p.Noise,
        ["gain"] = (double)p.Gain,
        ["seed"] = (double)p.Seed,
        ["pulse"] = (double)p.Pulse,
        ["pulseDepth"] = (double)p.PulseDepth,
        ["lowPass"] = (double)p.LowPass,
    };

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Bagger.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (Bagger.slnx) not found.");
    }

    private sealed record LabSound(string CSharp, string Label, string Description, LabParams Params);

    private sealed record LabParams(string Waveform, float Frequency, float EndFrequency, float Attack, float Hold, float Release, float Noise, float Gain, uint Seed, float Pulse, float PulseDepth, float LowPass);
}
