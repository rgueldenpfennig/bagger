using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Bagger.Core.Settings;

namespace Bagger.Web.Interop;

/// <summary>[JSImport] bindings to wwwroot/storage.js (registered as module "bagger/storage" in main.js).</summary>
[SupportedOSPlatform("browser")]
internal static partial class StorageInterop
{
    [JSImport("read", "bagger/storage")]
    internal static partial string? Read(string key);

    [JSImport("write", "bagger/storage")]
    internal static partial void Write(string key, string value);
}

/// <summary><see cref="IKeyValueStore"/> backed by the browser's <c>localStorage</c>.</summary>
[SupportedOSPlatform("browser")]
internal sealed class LocalStorageStore : IKeyValueStore
{
    public string? Read(string key) => StorageInterop.Read(key);

    public void Write(string key, string value) => StorageInterop.Write(key, value);
}
