using System.Security.Cryptography;
using System.Text.Json;
using System.Text;

namespace Orux.Application.Accounting;

internal sealed class RecallTracking(
    IGraphStore graph,
    IInvocationReader invocationData,
    IUsageStore usageData)
{
    internal static string RecallDigest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Match the actual admitted prompt after context reduction. Never retain a second transcript.
    internal void TraceRecall(string run, string attempt, IReadOnlyList<PromptPart>? prompt)
    {
        if (prompt == null)
            return;
        string root = invocationData.BudgetRoot(run);
        if (DiscoveryEvents.Navigation && root == run)
            graph.Present(root, ToolResults(prompt));
        if (!usageData.HasRecallReceipts(root))
            return;
        foreach (PromptPart part in prompt)
        {
            string? value = part.Role switch
            {
                "tool" when part.Data is { } data => ToolValue(data),
                "user" => part.Text,
                _ => null,
            };
            if (value == null)
                continue;
            string? origin = InvocationRun(part);
            if (origin == null)
                usageData.RecordAmbiguity(
                    attempt,
                    root,
                    RecallDigest(value));
            else
                usageData.RecordDelivery(
                    attempt,
                    root,
                    RecallDigest(value),
                    origin);
        }
    }

    private static Dictionary<string, string> ToolResults(IReadOnlyList<PromptPart> prompt)
    {
        Dictionary<string, string> results = [];
        foreach (PromptPart part in prompt)
        {
            if (InvocationRun(part) is { } origin && part.Data is { } data
                && ToolValue(data) is { } value)
                results[origin] = RecallDigest(value);
        }
        return results;
    }

    private static string? InvocationRun(PromptPart part)
    {
        if (part.Role != "tool" || part.Data is not { } data)
            return null;
        return data.TryGetProperty("InvocationRun", out JsonElement id)
            && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
    }

    private static string? ToolValue(JsonElement data)
    {
        if (!data.TryGetProperty("Result", out JsonElement result))
            return null;
        if (result.ValueKind == JsonValueKind.String)
        {
            try
            {
                result = JsonSerializer.Deserialize<JsonElement>(result.GetString()!);
            }
            catch (JsonException)
            {
                return null;
            }
        }
        return result.ValueKind == JsonValueKind.Object
            && result.TryGetProperty("value", out JsonElement value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
