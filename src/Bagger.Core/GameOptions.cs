using Bagger.Core.Soil;

namespace Bagger.Core;

/// <summary>
/// Start options from the command line; in the browser they come from the page's query, e.g.
/// <c>?arg=--terrain=test-slope</c>.
/// </summary>
/// <param name="Terrain">The soil the game starts with (<c>--terrain=flat|test-slope|test-pit</c>).</param>
public sealed record GameOptions(TestTerrain Terrain = TestTerrain.Flat)
{
    /// <summary>The prefix of the terrain option.</summary>
    public const string TerrainPrefix = "--terrain=";

    /// <summary>Reads the options from <paramref name="args"/>. Unknown arguments and values are ignored; the last valid one wins.</summary>
    public static GameOptions Parse(IEnumerable<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var options = new GameOptions();
        foreach (var arg in args)
        {
            if (arg.StartsWith(TerrainPrefix, StringComparison.Ordinal) && TestTerrains.TryParse(arg[TerrainPrefix.Length..], out var terrain))
            {
                options = options with { Terrain = terrain };
            }
        }

        return options;
    }
}
