using Orux.Application.Conversations.Commands;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Workflows;
using Orux.Workflows;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Orux.AI;

// Keep trusted invocation IDs outside editable Context. TraceRecall additionally
// checks the delivered value against the original receipt digest.
internal static class ContextOrigins
{
    private const string Key = "customOrigins";

    private static Dictionary<string, string> Read(ActivityExecutionContext c) =>
        c.GetProperty<string>(Key) is { } data
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(data)! : [];

    internal static HashSet<string> CallIds(JsonElement context) =>
        context.GetProperty("messages").EnumerateArray()
            .SelectMany(m => m.GetProperty("content").EnumerateArray())
            .Where(p => p.GetProperty("kind").GetString() == "call")
            .Select(p => p.GetProperty("callId").GetString()!)
            .ToHashSet(StringComparer.Ordinal);

    internal static void Retain(ActivityExecutionContext c, JsonElement context)
    {
        if (c.GetProperty<string>(Key) == null)
            return;
        HashSet<string> retained = CallIds(context);
        Dictionary<string, string> origins = Read(c);
        foreach (string id in origins.Keys.Where(id => !retained.Contains(id)).ToArray())
            origins.Remove(id);
        c.SetProperty(Key, origins.Count == 0 ? null : JsonSerializer.Serialize(origins));
    }

    internal static void Reset(ActivityExecutionContext c) =>
        c.SetProperty(Key, (string?)null);

    internal static void RecordTool(
        ActivityExecutionContext c,
        FunctionCallContent call,
        FunctionResultContent result)
    {
        if (c.GetService<IBrainGuidance>()?.InstructionsFor(c.ExecutionRunId()) == null)
            return;
        int round = c.GetProperty<int>("customRound");
        JsonElement body = JsonSerializer.SerializeToElement(
            new { round, call.Name, call.Arguments, result.Result },
            JsonSerializerOptions.Web);
        var command = new RecordConversationCallCommand(
            c.ExecutionRunId(),
            c.Id,
            round,
            c.GetProperty<int>("customToolIndex"),
            body);
        _ = c.GetRequiredService<ICommandBus>()
            .Send<RecordConversationCallCommand, bool>(command).Require();
    }

    internal static void Remember(ActivityExecutionContext c, string call, Invocation receipt)
    {
        if (receipt.Child == receipt.Root || receipt.Operational != null)
            return;
        Dictionary<string, string> origins = Read(c);
        origins[call] = receipt.Child;
        c.SetProperty(Key, JsonSerializer.Serialize(origins));
    }

    internal static void Restore(ActivityExecutionContext c, IEnumerable<ChatMessage> messages)
    {
        if (c.GetProperty<string>(Key) == null)
            return;
        Dictionary<string, string> origins = Read(c);
        foreach (FunctionResultContent result in messages.SelectMany(m => m.Contents)
            .OfType<FunctionResultContent>())
            if (origins.TryGetValue(result.CallId, out string? child))
                result.AdditionalProperties = new() { ["orux.invocation"] = child };
    }
}
