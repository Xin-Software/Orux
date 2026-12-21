using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Hosting;

// Empty text is a validation outcome for the graph. An empty JSON object is an
// explicit request to use the activation's pin. Neither operation changes state.
internal static class DecisionContracts
{
    internal static string Conversation(string stimulus)
    {
        JsonObject turn = JsonNode.Parse(stimulus)!.AsObject();
        if (turn["procedures"] is not JsonArray { Count: > 0 } options)
            return stimulus;
        foreach (JsonObject option in options.OfType<JsonObject>())
            option.Remove("design");
        return turn.ToJsonString();
    }

    internal static string Evidence(string stimulus, bool prediction)
    {
        JsonObject turn = JsonNode.Parse(stimulus)!.AsObject();
        string[] keep = prediction
            ? ["eventId", "source", "message", "obligation", "origin", "replyTo"]
            : ["eventId", "source", "message", "experiences", "beliefs"];
        foreach (string key in turn.Select(pair => pair.Key).Except(keep).ToArray())
            turn.Remove(key);
        turn["stage"] = prediction ? "prediction" : "consolidation";
        return turn.ToJsonString();
    }

    internal static ValueTask<(string, string)> Selection(string input) =>
        Validate(input, CheckSelection);

    internal static ValueTask<(string, string)> Judgement(string input, bool observed) =>
        Validate(input, data => CheckJudgement(data, observed));

    private static ValueTask<(string, string)> Validate(
        string input,
        Func<JsonElement, string> read
    )
    {
        try
        {
            JsonElement data = JsonSerializer.Deserialize<JsonElement>(Unwrap(input.Trim()));
            string result = read(data);
            return ValueTask.FromResult((result, result.Length == 0 ? "invalid" : "valid"));
        }
        catch (Exception error) when (error is JsonException or ApiError)
        {
            return ValueTask.FromResult(("", "invalid"));
        }
    }

    internal static string Unwrap(string text)
    {
        if (!text.EndsWith("```", StringComparison.Ordinal))
            return text;
        int end = text.IndexOf('\n');
        if (end < 0 || text[..end].TrimEnd() is not ("```" or "```json"))
            return text;
        return text[(end + 1)..^3].Trim();
    }

    private static string CheckSelection(JsonElement data)
    {
        Fields.Object(
            data,
            "contextId",
            "objective",
            "query",
            "consult",
            "reflect",
            "name",
            "semantic",
            "follow",
            "retain",
            "turns"
        );
        if (!data.EnumerateObject().Any())
            return "{}";
        Fields.Key(Fields.Text(data, "contextId", 128));
        CheckKey(data, "consult");
        CheckKey(data, "reflect");
        CheckKey(data, "name");
        if (Fields.Text(data, "query", 256) is { } query)
            DocumentRequests.Query(query);
        string? objective = Fields.Text(data, "objective", 256);
        if (objective != null && (string.IsNullOrWhiteSpace(objective) || objective.Contains('\0')))
            throw new ApiError(422, "invalid_objective");
        if (Fields.Number(data, "turns", 0) > 16)
            throw new ApiError(422, "invalid_turns");
        foreach (string field in new[] { "semantic", "follow", "retain" })
            if (data.TryGetProperty(field, out JsonElement value)
                && value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new ApiError(422, "invalid_flag");
        return data.GetRawText();
    }

    private static void CheckKey(JsonElement data, string name)
    {
        if (Fields.Text(data, name, 128) is { } key)
            Fields.Key(key);
    }

    private static bool SuggestImprovement(JsonElement data, bool observed)
    {
        if (!data.TryGetProperty("improvement", out JsonElement value))
            return false;
        if (value.ValueKind == JsonValueKind.False)
            return false;
        if (!observed || value.ValueKind != JsonValueKind.True)
            throw new ApiError(422, "invalid_improvement");
        return true;
    }

    private static string CheckJudgement(JsonElement data, bool observed)
    {
        Fields.Object(data, "evaluation", "explanation", "reflect", "improvement");
        string? evaluation = Fields.Text(data, "evaluation", 16);
        string? explanation = Fields.Text(data, "explanation", 2048);
        if (string.IsNullOrWhiteSpace(explanation)
            || evaluation is not ("confirmed" or "contradicted" or "unknown")
            || (!observed && evaluation != "unknown"))
            return "";
        CheckKey(data, "reflect");
        var result = new JsonObject { ["disposition"] = "handled", ["reply"] = explanation };
        if (SuggestImprovement(data, observed))
            result["reason"] = "improvement";
        if (evaluation != "unknown")
            result["evaluation"] = evaluation;
        if (Fields.Text(data, "reflect", 128) is { } id)
            result["reflect"] = id;
        return result.ToJsonString();
    }
}
