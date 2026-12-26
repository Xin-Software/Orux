using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal static class RecordJson
{
    internal static string Encode(object? value) =>
        JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    internal static JsonObject Object(string input) =>
        input.TrimStart().StartsWith('{') ? JsonNode.Parse(input)!.AsObject() : [];

    internal static string Query(string text)
    {
        if (text.Length <= 256)
            return text;
        return text[..(char.IsHighSurrogate(text[255]) ? 255 : 256)];
    }

    internal static string? OperationId(JsonObject request, bool replace)
    {
        if (request.Remove("operationId", out JsonNode? id))
            return "named:" + Fields.Key((string?)id);
        return replace ? null : "decision";
    }

    internal static void AddPressureCues(JsonObject view)
    {
        if (GC.GetGCMemoryInfo() is { HighMemoryLoadThresholdBytes: > 0 } memory
            && memory.MemoryLoadBytes >= memory.HighMemoryLoadThresholdBytes)
            view["runtimePressure"] = "Orux runtime reported high memory load at last GC.";
    }
}
