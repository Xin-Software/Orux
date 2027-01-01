using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal static class ExperiencePolicy
{
    internal static bool GraphTool(string method) => method switch
    {
        "read_memory" or "search_memory" => DiscoveryEvents.Navigation,
        "retrieveGraph" or "remember" or "encode" => DiscoveryEvents.Unified,
        _ => false,
    };

    internal static void AddDialogue(
        IQueryBus queries,
        ICommandBus commands,
        JsonObject view,
        BrainReceipt item,
        BrainSettings settings)
    {
        if (Read(queries, item, settings) is { } transcript)
        {
            view["experience"] = transcript as JsonObject
                ?? JsonSerializer.SerializeToNode(transcript, JsonSerializerOptions.Web);
            if (view["experience"] is JsonObject dialogue
                && dialogue["immediate"]?.GetValue<bool>() == true)
                FitValue(view, dialogue);
            RegisterDirectory(commands, item, view["experience"]);
            return;
        }
        int turns = settings.HistoryLimit;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (queries.Get<DialogueAttentionQuery, DialogueCue?>(
            new DialogueAttentionQuery(item, settings)).Require() is { } cue
            && Capacity.SerializedSize(view) + Capacity.SerializedSize(cue) + 128 < limit)
            view["memoryLink"] = JsonSerializer.SerializeToNode(cue, JsonSerializerOptions.Web);
        int remaining = Math.Min(limit / 3, limit - Capacity.SerializedSize(view) - 64);
        object[] recent = queries.Get<RecentTurnsQuery, object[]>(
            new RecentTurnsQuery(item, turns, remaining)).Require();
        if (recent.Length > 0)
            view["recent"] = JsonSerializer.SerializeToNode(recent, JsonSerializerOptions.Web);
        remaining -= Capacity.SerializedSize(recent);
        object? checkpoint = queries.Get<WorkingCheckpointQuery, object?>(
            new WorkingCheckpointQuery(item)).Require();
        if (checkpoint != null && Capacity.SerializedSize(checkpoint) + 32 < remaining)
        {
            view["workingState"] = JsonSerializer.SerializeToNode(checkpoint);
            remaining -= Capacity.SerializedSize(checkpoint) + 32;
        }
        object[] blocks = queries.Get<BlocksQuery, object[]>(new(item, turns)).Require();
        if (blocks.Length > 0 && Capacity.SerializedSize(blocks) + 32 < remaining)
            view["conversationBlocks"] = JsonSerializer.SerializeToNode(
                blocks,
                JsonSerializerOptions.Web);
    }

    // The workflow stores the entire orientation as a JSON string before inference.
    private static void FitValue(JsonObject view, JsonObject dialogue)
    {
        JsonArray recent = dialogue["recent"]!.AsArray();
        JsonArray cards = dialogue["memoryIndex"]!.AsArray();
        while (cards.Count > 0 && OverLimit())
            cards.RemoveAt(cards.Count - 1);
        while (recent.Count > 0 && OverLimit())
        {
            ConversationCompaction.PreserveAddress(dialogue, recent[0]!);
            recent.RemoveAt(0);
        }

        bool OverLimit() =>
            Capacity.SerializedSize(view.ToJsonString()) > Capacity.Current.ValueBytes;
    }

    private static void RegisterDirectory(
        ICommandBus commands,
        BrainReceipt item,
        JsonNode? context)
    {
        if (DiscoveryEvents.Navigation && context is JsonObject directory)
        {
            if (DiscoveryEvents.Immediate && directory["recent"] is JsonArray recent)
            {
                // Register addresses only. Keep transcripts out of the command payload.
                directory = new JsonObject
                {
                    ["addresses"] = new JsonArray(
                        recent.Select(turn => turn!["memoryId"]!.DeepClone()).ToArray()),
                    ["compacted"] = directory["compacted"]?.DeepClone(),
                    ["memoryIndex"] = directory["memoryIndex"]!.DeepClone(),
                };
            }
            _ = commands.Send<GraphOperationCommand, string>(
                new GraphOperationCommand(
                    item.RunId!,
                    item.RunId!,
                    "directory",
                    directory.ToJsonString())).Require();
        }
    }

    internal static object? Read(
        IQueryBus queries,
        BrainReceipt item,
        BrainSettings settings,
        string? search = null,
        IReadOnlyDictionary<string, long>? selected = null)
    {
        int bytes = HistoryBytes(settings);
        bool worker = DiscoveryEvents.Maintenance && DiscoveryEvents.IsDiscovery(item.EventId);
        if (bytes == 0 || (!worker && !BrainInbox.IsOperatorEvent(item.EventId)))
            return null;
        return queries.Get<ExperienceQuery, object?>(
            new ExperienceQuery(item, bytes, search, selected)).Require();
    }

    internal static void AddDirectory(
        IQueryBus queries,
        JsonArray matches,
        BrainReceipt item,
        BrainSettings settings,
        string query)
    {
        Dictionary<string, long> selected = [];
        foreach (JsonObject match in matches.OfType<JsonObject>())
            selected[match["id"]!.GetValue<string>()] = (long)match["revision"]!;
        if (selected.Count == 0)
            return;
        object? data = Read(queries, item, settings, query, selected);
        if (data is not Dictionary<string, object> directory)
            return;
        foreach (JsonObject match in matches.OfType<JsonObject>())
        {
            if (!directory.TryGetValue(match["id"]!.GetValue<string>(), out object? fields))
                continue;
            JsonObject view = RecordJson.Object(RecordJson.Encode(fields));
            foreach ((string name, JsonNode? value) in view)
                match[name] = value?.DeepClone();
        }
    }

    internal static void Preview(JsonObject evidence, string query)
    {
        if (evidence["documents"] is not JsonArray matches)
            return;
        foreach (JsonObject match in matches.OfType<JsonObject>())
        {
            if ((string?)match["id"] == query)
                continue;
            string[] keep = ["id", "name", "title", "description", "revision"];
            foreach (string key in match.Select(p => p.Key).Except(keep).ToArray())
                match.Remove(key);
            match["open"] = "open:" + (string?)match["id"];
        }
    }

    private static int HistoryBytes(BrainSettings settings)
    {
        if (settings.HistoryLimit == 0 || settings.RecallLimit == 0)
            return 0;
        string? raw = Environment.GetEnvironmentVariable("ORUX_EXPERIMENT_EXPERIENCE_BYTES");
        int bytes = 4096;
        if (!DiscoveryEvents.Navigation && (!int.TryParse(raw, out bytes) || bytes < 512))
            return 0;
        int ceiling = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        return DiscoveryEvents.Immediate ? ceiling : Math.Min(bytes, ceiling / 3);
    }
}
