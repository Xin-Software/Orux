using System.Text.Json.Nodes;

namespace Orux.Application.Brain;

/// <summary>Maintains recovery cues when history leaves the foreground request.</summary>
public static class ConversationCompaction
{
    internal const int AddressLimit = 8;

    /// <summary>Records a displaced exchange, oldest first, at either capacity limit.</summary>
    public static void PreserveAddress(JsonObject dialogue, JsonNode turn)
    {
        if (turn["memoryId"] is not JsonValue address)
            return;
        if (dialogue["compacted"] is not JsonObject summary)
        {
            summary = new JsonObject { ["count"] = 0, ["memories"] = new JsonArray() };
            dialogue["compacted"] = summary;
        }
        if (summary["memories"] is not JsonArray keys)
            return;
        summary["count"] = (int)summary["count"]! + 1;
        summary["pressure"] = true;
        summary["last"] = new JsonObject
        {
            ["id"] = address.DeepClone(),
            ["title"] = string.Concat(turn["message"]!.ToString().EnumerateRunes().Take(64)),
            ["description"] = string.Concat(turn["reply"]!.ToString().EnumerateRunes().Take(96)),
        };
        keys.Add(address.DeepClone());
        if (keys.Count > AddressLimit)
            keys.RemoveAt(0);
    }
}
