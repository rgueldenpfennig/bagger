using System.Numerics;
using Bagger.Core.Localization;

namespace Bagger.Core.Soil;

/// <summary>
/// The levels the player can choose in the pause menu; the test shapes let grounding be tried out before digging
/// exists.
/// </summary>
public enum TestTerrain
{
    /// <summary>A flat surface at height 0 (the default).</summary>
    Flat,

    /// <summary>Flat around the spawn point, then a ramp rising along +X to a plateau.</summary>
    TestSlope,

    /// <summary>A round pit ahead of the spawn point, as if dug out of the flat surface.</summary>
    TestPit,
}

/// <summary>Deterministic generators of the <see cref="TestTerrain"/>s.</summary>
public static class TestTerrains
{
    /// <summary>Where the slope's ramp starts along X, in meters.</summary>
    public const float SlopeStart = 6f;

    /// <summary>Where the slope's ramp ends (and the plateau begins) along X, in meters.</summary>
    public const float SlopeEnd = 22f;

    /// <summary>Rise per meter of the slope's ramp (0.2 is about 11.3°).</summary>
    public const float SlopeGrade = 0.2f;

    /// <summary>Depth of the pit's flat bottom below the surface, in meters.</summary>
    public const float PitDepth = 2f;

    /// <summary>Radius of the pit's flat bottom, in meters.</summary>
    public const float PitBottomRadius = 3f;

    /// <summary>Radius of the pit's rim, in meters; the walls slope down from it to the bottom.</summary>
    public const float PitRimRadius = 6f;

    /// <summary>Center of the pit on the ground (X, Z), in meters.</summary>
    public static readonly Vector2 PitCenter = new(12f, 0f);

    /// <summary>Creates the soil of <paramref name="terrain"/> on <paramref name="layout"/> (default: the game's grid).</summary>
    public static HeightfieldSoil Create(TestTerrain terrain, HeightfieldLayout? layout = null) => terrain switch
    {
        TestTerrain.Flat => new HeightfieldSoil(layout),
        TestTerrain.TestSlope => new HeightfieldSoil(layout, Slope),
        TestTerrain.TestPit => new HeightfieldSoil(layout, Pit, static (_, _) => 0f),
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, null),
    };

    /// <summary>The terrain's stable id, e.g. <c>"test-slope"</c> (item id in the level menu and snapshot value).</summary>
    public static string Name(TestTerrain terrain) => terrain switch
    {
        TestTerrain.Flat => "flat",
        TestTerrain.TestSlope => "test-slope",
        TestTerrain.TestPit => "test-pit",
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, null),
    };

    /// <summary>Translation key of the terrain's name in the level menu.</summary>
    public static string NameKey(TestTerrain terrain) => terrain switch
    {
        TestTerrain.Flat => TextKeys.LevelFlat,
        TestTerrain.TestSlope => TextKeys.LevelTestSlope,
        TestTerrain.TestPit => TextKeys.LevelTestPit,
        _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, null),
    };

    /// <summary>Height of <see cref="TestTerrain.TestSlope"/> at (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public static float Slope(float x, float z) => SlopeGrade * Math.Clamp(x - SlopeStart, 0f, SlopeEnd - SlopeStart);

    /// <summary>Height of <see cref="TestTerrain.TestPit"/> at (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public static float Pit(float x, float z)
    {
        var distance = Vector2.Distance(new Vector2(x, z), PitCenter);
        return -PitDepth * Math.Clamp((PitRimRadius - distance) / (PitRimRadius - PitBottomRadius), 0f, 1f);
    }
}
