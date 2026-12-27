using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class MemoryRecallIndex
{
    /// <summary>Records recall.</summary>
    public void RecordRecall(BrainReceipt item, string result, BrainEvidence[] sources)
    {
        if (Catalog.CurrentBlock.Value is not { } block || item.RunId == null)
            throw new InvalidOperationException("missing_recall_activity");
        _ = writer.Commands.Send<RecordRecallCommand, bool>(
            new RecordRecallCommand(item, result, sources, block)).Value;
    }
}

internal sealed partial class LedgerAccounting
{
    internal static string RecallDigest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Match the actual admitted prompt after context reduction. Never retain a second transcript.
    internal void TraceRecall(string run, string attempt, IReadOnlyList<PromptPart>? prompt)
    {
        if (prompt == null)
            return;
        string root = writer.BudgetRoot(run);
        if (writer.Usage.RecallReceipts.ReadTraceRecall(root) == null)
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
                writer.Usage.RecallAmbiguities.InsertTraceRecall(
                    attempt,
                    root,
                    RecallDigest(value));
            else
                writer.Usage.RecallDeliveries.InsertTraceRecall(
                    attempt,
                    root,
                    RecallDigest(value),
                    origin);
        }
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
