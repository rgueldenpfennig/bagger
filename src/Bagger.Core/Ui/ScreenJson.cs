using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bagger.Core.Ui;

/// <summary>Trim-safe (source-generated) JSON for <see cref="ScreenViewModel"/>, the contract with <c>ui.js</c>.</summary>
public static class ScreenJson
{
    /// <summary>Serializes the top screen's view model; null (no screen open) becomes the JSON literal <c>null</c>.</summary>
    public static string Serialize(ScreenViewModel? model) =>
        JsonSerializer.Serialize(model, ScreenJsonContext.Default.ScreenViewModel);

    /// <summary>Deserializes JSON produced by <see cref="Serialize"/>.</summary>
    public static ScreenViewModel? Deserialize(string json) =>
        JsonSerializer.Deserialize(json, ScreenJsonContext.Default.ScreenViewModel);
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ScreenViewModel))]
internal sealed partial class ScreenJsonContext : JsonSerializerContext;
