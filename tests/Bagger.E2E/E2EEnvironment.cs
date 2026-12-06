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

    private static StaticAppServer? _server;
    private static IPlaywright? _playwright;
    private static IBrowser? _browser;

    public static Uri BaseUrl => _server?.BaseUrl ?? throw NotInitialized();

    public static IBrowser Browser => _browser ?? throw NotInitialized();

    [AssemblyInitialize]
    public static async Task InitializeAsync(TestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var appRoot = Path.Combine(AppContext.BaseDirectory, "app", "wwwroot");
        _server = await StaticAppServer.StartAsync(appRoot);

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

    private static InvalidOperationException NotInitialized() =>
        new("E2E environment not initialized (AssemblyInitialize did not run).");
}
