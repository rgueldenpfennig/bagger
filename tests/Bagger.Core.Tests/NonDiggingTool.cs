using System.Numerics;
using Bagger.Core.Excavators;

namespace Bagger.Core.Tests;

/// <summary>A tool for the built-in stick that does not dig (like a hook): it never touches or moves soil.</summary>
internal sealed class NonDiggingTool : ITool
{
    public string Id => "hook";

    public string NameKey => "part.tool";

    public ComponentKind Kind => ComponentKind.Tool;

    public BoundingBox Bounds => default;

    public IReadOnlyList<MountPoint> MountPoints => [];

    public string CouplerClass => BuiltInParts.CouplerClass;

    public float Width => 1;

    public float Capacity => 1;

    public Vector3 TipPosition => Vector3.UnitX;

    public ToolDigging? Digging => null;
}
