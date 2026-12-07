using Bagger.Core.Localization;
using Bagger.Core.Settings;

namespace Bagger.Core.Tests;

internal sealed class FakeKeyValueStore : IKeyValueStore
{
    public Dictionary<string, string> Values { get; } = [];

    public int Writes { get; private set; }

    public string? Read(string key) => Values.GetValueOrDefault(key);

    public void Write(string key, string value)
    {
        Values[key] = value;
        Writes++;
    }
}

[TestClass]
public sealed class PlayerSettingsTests
{
    [TestMethod]
    public void Constructor_NormalizesTheLanguageCode()
    {
        var settings = new PlayerSettings("DE", UnitSystem.Imperial);

        Assert.AreEqual("de", settings.Language);
        Assert.AreEqual(UnitSystem.Imperial, settings.UnitSystem);
    }

    [TestMethod]
    public void Constructor_RejectsUnsupportedValues()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new PlayerSettings("fr", UnitSystem.Metric));
        Assert.ThrowsExactly<ArgumentException>(() => new PlayerSettings(null!, UnitSystem.Metric));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlayerSettings("en", (UnitSystem)9));
    }

    [TestMethod]
    public void Setters_RaiseChangedOncePerActualChange()
    {
        var settings = new PlayerSettings("en", UnitSystem.Metric);
        var changes = new List<(string Language, UnitSystem UnitSystem)>();
        settings.Changed += s => changes.Add((s.Language, s.UnitSystem));

        settings.Language = "de";
        settings.Language = "DE";
        settings.UnitSystem = UnitSystem.Imperial;
        settings.UnitSystem = UnitSystem.Imperial;

        CollectionAssert.AreEqual(
            new[] { ("de", UnitSystem.Metric), ("de", UnitSystem.Imperial) },
            changes);
    }

    [TestMethod]
    public void Setters_RejectUnsupportedValuesWithoutChanging()
    {
        var settings = new PlayerSettings("en", UnitSystem.Metric);
        var changed = false;
        settings.Changed += _ => changed = true;

        Assert.ThrowsExactly<ArgumentException>(() => settings.Language = "fr");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => settings.UnitSystem = (UnitSystem)(-1));

        Assert.IsFalse(changed);
        Assert.AreEqual("en", settings.Language);
        Assert.AreEqual(UnitSystem.Metric, settings.UnitSystem);
    }

    [TestMethod]
    [DataRow("de-DE", "de", UnitSystem.Metric)]
    [DataRow("en-US", "en", UnitSystem.Imperial)]
    [DataRow("de-US", "de", UnitSystem.Imperial)]
    [DataRow("fr-FR", "en", UnitSystem.Metric)]
    public void FromBrowser_DetectsLanguageAndUnitSystemSeparately(string locale, string language, UnitSystem unitSystem)
    {
        var settings = PlayerSettings.FromBrowser([locale]);

        Assert.AreEqual(language, settings.Language);
        Assert.AreEqual(unitSystem, settings.UnitSystem);
    }
}

[TestClass]
public sealed class SettingsStoreTests
{
    private static readonly string[] GermanBrowser = ["de-DE"];

    [TestMethod]
    public void Load_WithoutStoredSettings_UsesBrowserDefaults()
    {
        var settings = new SettingsStore(new FakeKeyValueStore()).Load(GermanBrowser);

        Assert.AreEqual("de", settings.Language);
        Assert.AreEqual(UnitSystem.Metric, settings.UnitSystem);
    }

    [TestMethod]
    public void Save_WritesVersionedJson()
    {
        var storage = new FakeKeyValueStore();

        new SettingsStore(storage).Save(new PlayerSettings("de", UnitSystem.Imperial));

        Assert.AreEqual("""{"version":1,"language":"de","unitSystem":"Imperial"}""", storage.Values[SettingsStore.StorageKey]);
    }

    [TestMethod]
    public void SaveAndLoad_RoundTripOverTheBrowserDefaults()
    {
        var storage = new FakeKeyValueStore();
        var store = new SettingsStore(storage);

        store.Save(new PlayerSettings("en", UnitSystem.Imperial));
        var loaded = store.Load(GermanBrowser);

        Assert.AreEqual("en", loaded.Language);
        Assert.AreEqual(UnitSystem.Imperial, loaded.UnitSystem);
    }

    [TestMethod]
    public void Save_SubscribedToChanged_PersistsEveryChange()
    {
        var storage = new FakeKeyValueStore();
        var store = new SettingsStore(storage);
        var settings = store.Load(GermanBrowser);
        settings.Changed += store.Save;

        settings.UnitSystem = UnitSystem.Imperial;
        settings.Language = "en";

        Assert.AreEqual(2, storage.Writes);
        var reloaded = store.Load(GermanBrowser);
        Assert.AreEqual("en", reloaded.Language);
        Assert.AreEqual(UnitSystem.Imperial, reloaded.UnitSystem);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("null")]
    [DataRow("{not json")]
    [DataRow("""{"language":5}""")]
    [DataRow("""[1,2]""")]
    [DataRow("""{"version":1}""")]
    [DataRow("""{"version":1,"language":"fr","unitSystem":"Furlongs"}""")]
    [DataRow("""{"version":1,"language":"","unitSystem":"1"}""")]
    public void Load_InvalidStoredSettings_FallBackToBrowserDefaults(string json)
    {
        var storage = new FakeKeyValueStore();
        storage.Values[SettingsStore.StorageKey] = json;

        var settings = new SettingsStore(storage).Load(GermanBrowser);

        Assert.AreEqual("de", settings.Language);
        Assert.AreEqual(UnitSystem.Metric, settings.UnitSystem);
    }

    [TestMethod]
    public void Load_KeepsEachValidValueOnItsOwn()
    {
        var storage = new FakeKeyValueStore();
        storage.Values[SettingsStore.StorageKey] = """{"version":1,"language":"EN","unitSystem":"Furlongs"}""";
        var store = new SettingsStore(storage);

        var settings = store.Load(GermanBrowser);
        storage.Values[SettingsStore.StorageKey] = """{"version":1,"language":"xx","unitSystem":"imperial"}""";
        var other = store.Load(GermanBrowser);

        Assert.AreEqual(("en", UnitSystem.Metric), (settings.Language, settings.UnitSystem));
        Assert.AreEqual(("de", UnitSystem.Imperial), (other.Language, other.UnitSystem));
    }

    [TestMethod]
    public void Arguments_AreRequired()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new SettingsStore(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new SettingsStore(new FakeKeyValueStore()).Save(null!));
    }
}
