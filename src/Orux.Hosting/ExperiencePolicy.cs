using Orux.Application;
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
        BrainReceipt item)
    {
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        int remaining = limit - Capacity.SerializedSize(view.ToJsonString());
        JsonObject dialogue = queries.Get<ExperienceQuery, JsonObject>(
            new ExperienceQuery(item, remaining)).Require();
        view["experience"] = dialogue;
        if (dialogue["compacted"] != null
            || dialogue["recent"]!.AsArray().Any(t => t!["memoryId"] != null))
            RegisterDirectory(commands, item, dialogue);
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
}
