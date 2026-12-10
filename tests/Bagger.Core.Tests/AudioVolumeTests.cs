using Bagger.Core.Audio;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class AudioVolumeTests
{
    [TestMethod]
    public void Default_IsMaster80Effects100SoundOn()
    {
        var volume = AudioVolume.Default;

        Assert.AreEqual(80, volume.Master);
        Assert.AreEqual(100, volume.Effects);
        Assert.IsFalse(volume.Muted);
    }

    [TestMethod]
    [DataRow(-50, 0)]
    [DataRow(0, 0)]
    [DataRow(4, 0)]
    [DataRow(5, 10)]
    [DataRow(44, 40)]
    [DataRow(45, 50)]
    [DataRow(70, 70)]
    [DataRow(100, 100)]
    [DataRow(250, 100)]
    [DataRow(int.MinValue, 0)]
    [DataRow(int.MaxValue, 100)]
    public void Normalize_ClampsAndSnapsToTheStep(int percent, int expected) =>
        Assert.AreEqual(expected, AudioVolume.Normalize(percent));

    [TestMethod]
    public void Constructor_And_With_NormalizeBothVolumes()
    {
        var volume = new AudioVolume(123, -7);
        var changed = volume with { Master = 33, Effects = 66 };

        Assert.AreEqual((100, 0), (volume.Master, volume.Effects));
        Assert.AreEqual((30, 70), (changed.Master, changed.Effects));
    }

    [TestMethod]
    [DataRow(0, 0f)]
    [DataRow(10, 0.01f)]
    [DataRow(50, 0.25f)]
    [DataRow(80, 0.64f)]
    [DataRow(100, 1f)]
    public void Gain_IsTheSquareOfTheSliderFraction(int percent, float gain) =>
        Assert.AreEqual(gain, AudioVolume.Gain(percent), 1e-6f);

    [TestMethod]
    public void Gain_RisesWithEveryStep()
    {
        for (var percent = AudioVolume.StepPercent; percent <= AudioVolume.MaxPercent; percent += AudioVolume.StepPercent)
        {
            Assert.IsGreaterThan(AudioVolume.Gain(percent - AudioVolume.StepPercent), AudioVolume.Gain(percent));
        }
    }

    [TestMethod]
    public void Gains_FollowMasterAndEffects()
    {
        var volume = new AudioVolume(50, 80);

        Assert.AreEqual(0.25f, volume.MasterGain, 1e-6f);
        Assert.AreEqual(0.64f, volume.EffectsGain, 1e-6f);
    }

    [TestMethod]
    public void Muted_SilencesTheMasterAndKeepsTheVolumes()
    {
        var volume = new AudioVolume(60, 40) with { Muted = true };
        var unmuted = volume with { Muted = false };

        Assert.AreEqual(0f, volume.MasterGain);
        Assert.AreEqual((60, 40), (volume.Master, volume.Effects));
        Assert.AreEqual(0.36f, unmuted.MasterGain, 1e-6f);
    }
}
