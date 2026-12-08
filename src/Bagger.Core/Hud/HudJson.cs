using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bagger.Core.Hud;

/// <summary>Trim-safe (source-generated) JSON for <see cref="HudTexts"/>, the contract with <c>hud.js</c>.</summary>
public static class HudJson
{
    /// <summary>Serializes the HUD's texts using camelCase property names.</summary>
    public static string Serialize(HudTexts texts) =>
        JsonSerializer.Serialize(texts, HudJsonContext.Default.HudTexts);

    /// <summary>Deserializes JSON produced by <see cref="Serialize"/>.</summary>
    public static HudTexts Deserialize(string json) =>
        JsonSerializer.Deserialize(json, HudJsonContext.Default.HudTexts)
        ?? throw new JsonException("HUD texts JSON was null.");
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HudTexts))]
internal sealed partial class HudJsonContext : JsonSerializerContext;
