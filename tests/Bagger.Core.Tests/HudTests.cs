using Bagger.Core.Excavators;
using Bagger.Core.Hud;
using Bagger.Core.Input;
using Bagger.Core.Localization;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class HudTests
{
    private const char Nbsp = UnitFormatter.NoBreakSpace;

    private static HudModel Create(string language, UnitSystem units, double speed, double? fill = null, CameraMode camera = CameraMode.Chase) =>
        HudModel.Create(new Localizer(language, units), TextKeys.PartBucket, fill, speed, camera, keyHelpVisible: true);

    [TestMethod]
    [DataRow(0.0, "0.0\u00A0km/h")]
    [DataRow(1.5, "5.4\u00A0km/h")]
    [DataRow(3.0, "11\u00A0km/h")]
    [DataRow(-1.5, "5.4\u00A0km/h")]
    public void Create_Metric_ShowsGroundSpeedInKmh(double speed, string expected)
    {
        Assert.AreEqual(expected, Create("en", UnitSystem.Metric, speed).Speed);
    }

    [TestMethod]
    [DataRow(1.5, "3.4\u00A0mph")]
    [DataRow(4.5, "10\u00A0mph")]
    public void Create_Imperial_ShowsGroundSpeedInMph(double speed, string expected)
    {
        Assert.AreEqual(expected, Create("en", UnitSystem.Imperial, speed).Speed);
    }

    [TestMethod]
    public void Create_InGerman_UsesGermanNumbersAndNames()
    {
        var hud = Create("de", UnitSystem.Metric, 1.5, fill: 0.4, camera: CameraMode.Cab);

        Assert.AreEqual($"5,4{Nbsp}km/h", hud.Speed);
        Assert.AreEqual("Tieflöffel", hud.Tool);
        Assert.AreEqual("Kabine", hud.Camera);
        Assert.AreEqual("40 %", hud.Fill);
    }

    [TestMethod]
    public void Create_InEnglish_ShowsToolCameraAndVisibility()
    {
        var hud = Create("en", UnitSystem.Metric, 0);

        Assert.IsTrue(hud.Visible);
        Assert.IsTrue(hud.KeyHelpVisible);
        Assert.AreEqual("Bucket", hud.Tool);
        Assert.AreEqual("Chase", hud.Camera);
        Assert.AreEqual(string.Empty, hud.Fill, "No fill to show before digging.");
    }

    [TestMethod]
    [DataRow(0.0, "0%")]
    [DataRow(0.125, "13%")]
    [DataRow(0.994, "99%")]
    [DataRow(1.0, "100%")]
    [DataRow(1.7, "100%")]
    [DataRow(-0.2, "0%")]
    [DataRow(double.NaN, "0%")]
    public void FormatFill_RoundsToWholePercentWithinRange(double fill, string expected)
    {
        Assert.AreEqual(expected, HudModel.FormatFill(fill, new Localizer("en", UnitSystem.Metric)));
    }

    [TestMethod]
    public void Create_RejectsMissingArguments()
    {
        var locale = new Localizer("en", UnitSystem.Metric);
        Assert.ThrowsExactly<ArgumentNullException>(() => HudModel.Create(null!, TextKeys.PartBucket, null, 0, CameraMode.Chase, false));
        Assert.ThrowsExactly<ArgumentException>(() => HudModel.Create(locale, string.Empty, null, 0, CameraMode.Chase, false));
        Assert.ThrowsExactly<ArgumentNullException>(() => HudModel.FormatFill(0.5, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => HudTexts.Create(null!, new KeyboardBindings(KeyMap.Default)));
    }

    [TestMethod]
    public void Hidden_ShowsNothing()
    {
        Assert.AreEqual(new HudModel(false, false, "", "", "", ""), HudModel.Hidden);
    }

    [TestMethod]
    public void Texts_InGerman_RoundTripThroughJson()
    {
        var texts = HudTexts.Create(Translations.For("de"), new KeyboardBindings(KeyMap.Default));

        var json = HudJson.Serialize(texts);
        var back = HudJson.Deserialize(json);

        Assert.AreEqual("Maschine", back.Label);
        Assert.AreEqual("Tempo", back.SpeedLabel);
        Assert.AreEqual("Steuerung", back.KeyHelp.Title);
        Assert.AreEqual("Fahren", back.KeyHelp.Groups[0].Title);
        StringAssert.Contains(json, "\"keyHelp\":{\"title\":\"Steuerung\"");
        StringAssert.Contains(json, "\"keys\":[[\"W\",\"S\"]]");
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => HudJson.Deserialize("null"));
    }

    [TestMethod]
    public void Presenter_FirstModelIsPushed_ThenNothingWhileUnchanged()
    {
        var presenter = new HudPresenter();
        var hud = Create("en", UnitSystem.Metric, 0);

        Assert.IsTrue(presenter.TryTakeUpdate(hud, 0, out var first));
        Assert.AreSame(hud, first);
        Assert.IsFalse(presenter.TryTakeUpdate(Create("en", UnitSystem.Metric, 0), 1000, out var second), "Equal values need no push.");
        Assert.IsNull(second);
    }

    [TestMethod]
    public void Presenter_ThrottlesSpeedChanges_ButDeliversTheLastValue()
    {
        var presenter = new HudPresenter();
        presenter.TryTakeUpdate(Create("en", UnitSystem.Metric, 0), 0, out _);

        Assert.IsFalse(presenter.TryTakeUpdate(Create("en", UnitSystem.Metric, 1), 100, out _), "Too soon after the last push.");
        Assert.IsTrue(presenter.TryTakeUpdate(Create("en", UnitSystem.Metric, 1.5), HudPresenter.GaugeIntervalMs, out var update));
        Assert.AreEqual($"5.4{Nbsp}km/h", update.Speed);
        Assert.IsFalse(presenter.TryTakeUpdate(Create("en", UnitSystem.Metric, 1.5, fill: 0.5), HudPresenter.GaugeIntervalMs + 10, out _), "Fill is a gauge too.");
    }

    [TestMethod]
    public void Presenter_PushesOtherChangesImmediately()
    {
        var presenter = new HudPresenter();
        var hud = Create("en", UnitSystem.Metric, 0);
        presenter.TryTakeUpdate(hud, 0, out _);

        Assert.IsTrue(presenter.TryTakeUpdate(hud with { KeyHelpVisible = false, Speed = "x" }, 1, out _), "Visibility.");
        Assert.IsTrue(presenter.TryTakeUpdate(hud with { KeyHelpVisible = false, Speed = "x", Tool = "Ditch bucket" }, 2, out _), "Tool.");
        Assert.IsTrue(presenter.TryTakeUpdate(hud with { KeyHelpVisible = false, Speed = "x", Tool = "Ditch bucket", Camera = "Cab" }, 3, out _), "Camera.");
        Assert.IsTrue(presenter.TryTakeUpdate(HudModel.Hidden, 4, out _), "Hiding.");
        Assert.ThrowsExactly<ArgumentNullException>(() => presenter.TryTakeUpdate(null!, 5, out _));
    }
}
