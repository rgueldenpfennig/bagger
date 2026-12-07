using Bagger.Core.Ui;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class ScreenJsonTests
{
    private static readonly ScreenViewModel Model = new(
        "settings",
        "Settings",
        Modal: true,
        [
            new ScreenItemViewModel("back", ScreenItemKind.Button, "Back", true, [], -1),
            new ScreenItemViewModel("units", ScreenItemKind.OptionGroup, "Units", false, ["Metric", "Imperial"], 1),
        ],
        FocusedItem: "back");

    [TestMethod]
    public void Serialize_UsesCamelCaseContractForUiJs()
    {
        var json = ScreenJson.Serialize(Model);

        Assert.AreEqual(
            """{"id":"settings","title":"Settings","modal":true,"items":[{"id":"back","kind":"Button","label":"Back","enabled":true,"options":[],"selected":-1},{"id":"units","kind":"OptionGroup","label":"Units","enabled":false,"options":["Metric","Imperial"],"selected":1}],"focusedItem":"back"}""",
            json);
    }

    [TestMethod]
    public void Serialize_TextItem_HasKindText()
    {
        var model = new ScreenViewModel("garage", "Garage", true, [new ScreenItemViewModel("error", ScreenItemKind.Text, "Oops", false, [], -1)], null);

        var json = ScreenJson.Serialize(model);

        Assert.Contains("""{"id":"error","kind":"Text","label":"Oops","enabled":false,"options":[],"selected":-1}""", json);
    }

    [TestMethod]
    public void Serialize_NoteItem_HasKindNote()
    {
        var model = new ScreenViewModel("main-menu", "Bagger", true, [new ScreenItemViewModel("version", ScreenItemKind.Note, "Version 0.1.0", false, [], -1)], null);

        var json = ScreenJson.Serialize(model);

        Assert.Contains("""{"id":"version","kind":"Note","label":"Version 0.1.0","enabled":false,"options":[],"selected":-1}""", json);
    }

    [TestMethod]
    public void Deserialize_RoundTrips()
    {
        var copy = ScreenJson.Deserialize(ScreenJson.Serialize(Model));

        Assert.IsNotNull(copy);
        Assert.AreEqual(Model.Id, copy.Id);
        Assert.AreEqual(Model.Title, copy.Title);
        Assert.AreEqual(Model.Modal, copy.Modal);
        Assert.AreEqual(Model.FocusedItem, copy.FocusedItem);
        Assert.HasCount(2, copy.Items);
        for (var i = 0; i < Model.Items.Count; i++)
        {
            Assert.AreEqual(Model.Items[i].Id, copy.Items[i].Id);
            Assert.AreEqual(Model.Items[i].Kind, copy.Items[i].Kind);
            Assert.AreEqual(Model.Items[i].Label, copy.Items[i].Label);
            Assert.AreEqual(Model.Items[i].Enabled, copy.Items[i].Enabled);
            CollectionAssert.AreEqual(Model.Items[i].Options.ToArray(), copy.Items[i].Options.ToArray());
            Assert.AreEqual(Model.Items[i].Selected, copy.Items[i].Selected);
        }
    }

    [TestMethod]
    public void NoScreen_IsTheNullLiteral()
    {
        Assert.AreEqual("null", ScreenJson.Serialize(null));
        Assert.IsNull(ScreenJson.Deserialize("null"));
    }
}
