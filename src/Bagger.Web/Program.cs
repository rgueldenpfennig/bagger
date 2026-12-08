// Entry point of the WebAssembly module. main.js passes the page's query arguments (e.g.
// ?arg=--terrain=test-slope) and later starts the game via GameHost.Start once the runtime is ready.
if (OperatingSystem.IsBrowser())
{
    Bagger.Web.GameHost.SetArguments(args);
}

return 0;
