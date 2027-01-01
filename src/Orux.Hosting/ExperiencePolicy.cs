using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal static class ExperiencePolicy
{
    internal static bool GraphTool(string method) =>
        method switch
        {
            "read_memory" or "search_memory" or "memory_tree" or "retrieveGraph" => true,
            "remember" or "encode" => true,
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
            AddTranscript(commands, view, item, transcript);
            return;
        }
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        int remaining = Math.Min(limit / 3, limit - Capacity.SerializedSize(view) - 64);
        object[] recent = queries.Get<RecentTurnsQuery, object[]>(
            new RecentTurnsQuery(item, int.MaxValue, remaining)).Require();
        if (recent.Length > 0)
            view["recent"] = JsonSerializer.SerializeToNode(recent, JsonSerializerOptions.Web);
    }

    private static void AddTranscript(
        ICommandBus commands,
        JsonObject view,
        BrainReceipt item,
        object transcript)
    {
        view["experience"] = transcript as JsonObject
            ?? JsonSerializer.SerializeToNode(transcript, JsonSerializerOptions.Web);
        if (view["experience"] is not JsonObject dialogue)
            return;
        FitValue(view, dialogue);
        RegisterDirectory(commands, item, dialogue);
    }

    // The workflow stores the entire orientation as a JSON string before inference.
    private static void FitValue(JsonObject view, JsonObject dialogue)
    {
        JsonArray recent = dialogue["recent"]!.AsArray();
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
        JsonObject directory)
    {
        // Register addresses only. Keep transcripts out of the command payload.
        JsonArray recent = directory["recent"]!.AsArray();
        var addresses = new JsonObject
        {
            ["addresses"] = new JsonArray(
                recent.Select(turn => turn!["memoryId"]!.DeepClone()).ToArray()),
            ["compacted"] = directory["compacted"]?.DeepClone(),
        };
        _ = commands.Send<GraphOperationCommand, string>(
            new GraphOperationCommand(
                item.RunId!,
                item.RunId!,
                "directory",
                addresses.ToJsonString())).Require();
    }

    internal static object? Read(
        IQueryBus queries,
        BrainReceipt item,
        BrainSettings settings,
        string? search = null,
        IReadOnlyDictionary<string, long>? selected = null)
    {
        int bytes = HistoryBytes(settings);
        bool worker = DiscoveryEvents.IsDiscovery(item.EventId);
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
        return Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
    }
}
