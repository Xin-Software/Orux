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
        if (dialogue["compacted"] is not JsonObject directory)
        {
            directory = new JsonObject { ["count"] = 0, ["memories"] = new JsonArray() };
            dialogue["compacted"] = directory;
        }
        if (directory["memories"] is not JsonArray keys)
            return;
        directory["count"] = (int)directory["count"]! + 1;
        keys.Add(address.DeepClone());
        if (keys.Count > AddressLimit)
            keys.RemoveAt(0);
    }
}
