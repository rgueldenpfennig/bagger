using Microsoft.Playwright;

namespace Bagger.E2E;

/// <summary>
/// Assembly-wide fixture: serves the published app and launches one headless Chromium for all tests.
/// </summary>
[TestClass]
public static class E2EEnvironment
{
    /// <summary>
    /// Optional path to a Chromium executable. Set it where Playwright's own browser download is not
    /// available (e.g. sandboxed agent containers with a preinstalled Chromium).
    /// </summary>
    public const string ChromiumPathVariable = "BAGGER_E2E_CHROMIUM_PATH";

    /// <summary>
    /// Optional path to the built website (default: <c>site/dist</c> of this repository). Without a built
    /// site the website tests are inconclusive locally and fail in CI.
    /// </summary>
    public const string SitePathVariable = "BAGGER_E2E_SITE_PATH";

    private static StaticAppServer? _server;
    private static IPlaywright? _playwright;
    private static IBrowser? _browser;

    public static Uri BaseUrl => _server?.BaseUrl ?? throw NotInitialized();

    public static IBrowser Browser => _browser ?? throw NotInitialized();

    /// <summary>The built website served at <see cref="SiteUrl"/>, or null when it has not been built.</summary>
    public static string? SiteRoot { get; private set; }

    /// <summary>The website's home page: <c>/bagger/</c> on the test server, as on GitHub Pages.</summary>
    public static Uri SiteUrl => new(BaseUrl, StaticAppServer.SitePath.TrimStart('/') + "/");

    [AssemblyInitialize]
    public static async Task InitializeAsync(TestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var appRoot = Path.Combine(AppContext.BaseDirectory, "app", "wwwroot");
        SiteRoot = FindSite();
        _server = await StaticAppServer.StartAsync(appRoot, SiteRoot);

        _playwright = await Playwright.CreateAsync();
        var executablePath = Environment.GetEnvironmentVariable(ChromiumPathVariable);
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            ExecutablePath = string.IsNullOrWhiteSpace(executablePath) ? null : executablePath,
        });
    }

    [AssemblyCleanup]
    public static async Task CleanupAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();

        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    private static string? FindSite()
    {
        var configured = Environment.GetEnvironmentVariable(SitePathVariable);
        var path = string.IsNullOrWhiteSpace(configured) ? FindRepositorySite() : Path.GetFullPath(configured);
        return path is not null && File.Exists(Path.Combine(path, "index.html")) ? path : null;
    }

    private static string? FindRepositorySite()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Bagger.slnx")))
            {
                return Path.Combine(dir.FullName, "site", "dist");
            }
        }

        return null;
    }

    private static InvalidOperationException NotInitialized() =>
        new("E2E environment not initialized (AssemblyInitialize did not run).");
}
