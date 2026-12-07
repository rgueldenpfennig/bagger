using System.Reflection;

namespace Bagger.E2E;

[TestClass]
public sealed class VersionTests : BrowserTest
{
    [TestMethod]
    public async Task MainMenu_ShowsTheBuildVersion()
    {
        await OpenMainMenuAsync();

        var state = await WaitForStateAsync(s => s.GameState == "MainMenu");

        // This test assembly is built with the same -p:Version (and commit) as the published app, so its
        // version without the commit hash is the one the game must show, e.g. "0.2.0" or "0.3.0-dev".
        var informational = typeof(VersionTests).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var expected = informational.Split('+')[0];
        Assert.AreEqual(expected, state.Version.Split('+')[0], state.ToString());
        Assert.AreEqual($"Version {state.Version}", await Page.GetByTestId("item-main-menu-version").TextContentAsync());
        Assert.IsEmpty(PageErrors, string.Join(Environment.NewLine, PageErrors));
    }
}
