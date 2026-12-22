using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Core;

namespace Orux.AI;

// Keep trusted invocation IDs outside editable Context. TraceRecall additionally
// checks the delivered value against the original receipt digest.
internal static class ContextOrigins
{
    private const string Key = "customOrigins";

    private static Dictionary<string, string> Read(ActivityExecutionContext c) =>
        c.GetProperty<string>(Key) is { } data
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(data)! : [];

    internal static void Reset(ActivityExecutionContext c) =>
        c.SetProperty(Key, (string?)null);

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
