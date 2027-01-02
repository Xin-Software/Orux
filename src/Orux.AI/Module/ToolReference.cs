using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.Application.Brain;

namespace Orux.AI;

internal static class ToolReference
{
    internal static ChatMessage Replace(
        ChatMessage message,
        string exchange,
        ref int offset)
    {
        var results = new List<AIContent>();
        foreach (FunctionResultContent result in message.Contents.OfType<FunctionResultContent>())
        {
            string id = exchange + ConversationCompaction.CallSeparator + (++offset);
            results.Add(new FunctionResultContent(result.CallId, id + " " + Outcome(result)));
        }
        return new(ChatRole.Tool, results);
    }

    private static string Outcome(FunctionResultContent result)
    {
        if (result.Result is not JsonElement { ValueKind: JsonValueKind.Object } root)
            return "recorded";
        if (root.TryGetProperty("exitCode", out JsonElement code)
            && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out int exit))
            return $"exit {exit}";
        if (!root.TryGetProperty("outcome", out JsonElement outcome))
            return "recorded";
        if (outcome.ValueKind != JsonValueKind.String)
            return "recorded";
        if (!outcome.ValueEquals("done"))
            return outcome.ValueEquals("failed") ? "failed" : "recorded";
        if (!root.TryGetProperty("value", out JsonElement value)
            || value.ValueKind != JsonValueKind.String)
            return "done";
        string text = value.GetString()!;
        if (!text.StartsWith('{'))
            return "done";
        try
        {
            using JsonDocument page = JsonDocument.Parse(text);
            return Describe(page.RootElement);
        }
        catch (JsonException)
        {
            return "done";
        }
    }

    private static string Describe(JsonElement page)
    {
        if (page.TryGetProperty("error", out _))
            return "error";
        if (page.TryGetProperty("cards", out JsonElement cards)
            && cards.ValueKind == JsonValueKind.Array)
            return cards.GetArrayLength() == 0 ? "no matches" : Ids(cards);
        if (page.TryGetProperty("documents", out JsonElement docs)
            && docs.ValueKind == JsonValueKind.Array && docs.GetArrayLength() > 0)
            return "read " + Ids(docs);
        return "done";
    }

    internal static bool IsMemory(string key) =>
        key.Length > 1 && key[0] == 'm' && key.Skip(1).All(char.IsAsciiDigit);

    private static string Ids(JsonElement rows)
    {
        var ids = new List<string>();
        foreach (JsonElement row in rows.EnumerateArray().Take(4))
        {
            if (row.ValueKind != JsonValueKind.Object
                || !row.TryGetProperty("id", out JsonElement key)
                || key.ValueKind != JsonValueKind.String)
                continue;
            if (key.GetString() is { Length: <= 21 } id && IsMemory(id))
                ids.Add(id);
        }
        return ids.Count == 0 ? "results" : string.Join(" ", ids);
    }
}
