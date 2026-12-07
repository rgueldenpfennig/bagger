using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bagger.Core.Diagnostics;

/// <summary>Trim-safe (source-generated) JSON serialization of <see cref="EngineSnapshot"/>.</summary>
public static class EngineSnapshotJson
{
    /// <summary>Serializes a snapshot using camelCase property names.</summary>
    public static string Serialize(EngineSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, EngineSnapshotJsonContext.Default.EngineSnapshot);

    /// <summary>Deserializes a snapshot produced by <see cref="Serialize"/>.</summary>
    public static EngineSnapshot Deserialize(string json) =>
        JsonSerializer.Deserialize(json, EngineSnapshotJsonContext.Default.EngineSnapshot)
        ?? throw new JsonException("Snapshot JSON was null.");
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(EngineSnapshot))]
internal sealed partial class EngineSnapshotJsonContext : JsonSerializerContext;
