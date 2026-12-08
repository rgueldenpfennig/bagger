using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace Bagger.E2E;

/// <summary>
/// Serves the published wwwroot folder on a random loopback port with Kestrel. With a built website, it also
/// serves the site under <see cref="SitePath"/> the way GitHub Pages does, with the game at its <c>play/</c>.
/// </summary>
public sealed class StaticAppServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StaticAppServer(WebApplication app, Uri baseUrl)
    {
        _app = app;
        BaseUrl = baseUrl;
    }

    /// <summary>The path the website is served under, as on GitHub Pages (<c>/bagger/</c>).</summary>
    public const string SitePath = "/bagger";

    public Uri BaseUrl { get; }

    /// <summary>
    /// Starts the server: the game at <c>/</c> and, when <paramref name="siteRoot"/> is given, the built
    /// website at <c>/bagger/</c> with the game at <c>/bagger/play/</c> (in place of the site's own copy).
    /// </summary>
    public static async Task<StaticAppServer> StartAsync(string webRoot, string? siteRoot = null)
    {
        if (!File.Exists(Path.Combine(webRoot, "index.html")))
        {
            throw new InvalidOperationException(
                $"Published app not found at '{webRoot}'. Build the Bagger.E2E project (it publishes Bagger.Web).");
        }

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { WebRootPath = webRoot });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        if (siteRoot is not null)
        {
            // Map strips the prefix into PathBase, so both folders are served exactly as Pages serves them.
            app.Map(SitePath + "/play", play => ServeFolder(play, webRoot));
            app.Map(SitePath, site => ServeFolder(site, siteRoot));
        }

        ServeFolder(app, webRoot);

        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features
            .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
        return new StaticAppServer(app, new Uri(address.TrimEnd('/') + "/"));
    }

    private static void ServeFolder(IApplicationBuilder app, string root)
    {
        var files = new PhysicalFileProvider(root);
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".wasm"] = "application/wasm";
        contentTypes.Mappings[".dat"] = "application/octet-stream";

        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = contentTypes,
            ServeUnknownFileTypes = true,
        });
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
