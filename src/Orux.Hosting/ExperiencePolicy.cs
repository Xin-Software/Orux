using Orux.Application;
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

    internal static void RegisterDirectory(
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
        return DiscoveryEvents.Immediate ? ceiling / 3 : Math.Min(bytes, ceiling / 3);
    }
}
