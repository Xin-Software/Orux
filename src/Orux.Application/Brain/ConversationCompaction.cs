using System.Text.Json.Nodes;

namespace Orux.Application.Brain;

/// <summary>Maintains recovery cues when history leaves the foreground request.</summary>
public static class ConversationCompaction
{
    internal const int AddressLimit = 8;

    /// <summary>Separates an exchange address from its one-based tool call number.</summary>
    public const string CallSeparator = "/c";

    /// <summary>Formats a compact range of recoverable results.</summary>
    public static string CallRange(string id, int count)
    {
        string first = id + CallSeparator + "1";
        return count == 1 ? first : $"{first} through {id}{CallSeparator}{count}";
    }

    /// <summary>Records a displaced exchange, oldest first, at either capacity limit.</summary>
    public static void PreserveAddress(JsonObject dialogue, JsonNode turn)
    {
        if (turn["memoryId"] is not JsonValue address)
            return;
        if (dialogue["compacted"] is not JsonObject directory)
        {
            directory = new JsonObject { ["memories"] = new JsonArray() };
            dialogue["compacted"] = directory;
        }
        if (directory["memories"] is not JsonArray keys)
            return;
        keys.Add(address.DeepClone());
        if (keys.Count > AddressLimit)
            keys.RemoveAt(0);
    }
}
