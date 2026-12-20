using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal void RecordRecall(BrainReceipt item, string result, BrainEvidence[] sources)
    {
        if (Catalog.CurrentBlock.Value is not { } block || item.RunId == null)
            throw new InvalidOperationException("missing_recall_activity");
        writer.Write(
            () =>
            {
                writer.Exec(
                    """
                    INSERT OR IGNORE INTO recall_receipts(root,run,visit,digest,sources)
                    VALUES($0,$1,$2,$3,$4)
                    """,
                    item.RunId,
                    block.Run,
                    block.Visit,
                    SqliteAccounting.RecallDigest(result),
                    JsonSerializer.Serialize(sources)
                );
                // Keep the legacy inbox projection ordered and distinct across refinements.
                if (writer.Scalar(
                    "SELECT sources FROM brain_inbox WHERE run=$0 " +
                        "AND state IN ('running','discovering')",
                    item.RunId
                ) is string prior)
                {
                    BrainEvidence[] seen = JsonSerializer.Deserialize<BrainEvidence[]>(prior)!;
                    writer.Exec(
                        "UPDATE brain_inbox SET sources=$1 WHERE run=$0",
                        item.RunId,
                        JsonSerializer.Serialize(seen.Union(sources))
                    );
                }
                return true;
            }
        );
    }
}

internal sealed partial class SqliteAccounting
{
    internal static string RecallDigest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Match the actual admitted prompt after context reduction. Never retain a second transcript.
    private void TraceRecall(string run, string attempt, IReadOnlyList<PromptPart>? prompt)
    {
        if (prompt == null)
            return;
        string root = writer.BudgetRoot(run);
        if (writer.Scalar("SELECT 1 FROM recall_receipts WHERE root=$0 LIMIT 1", root) == null)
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
                writer.Exec(
                    """
                    INSERT OR IGNORE INTO recall_ambiguities
                    SELECT $0,id FROM recall_receipts WHERE root=$1 AND digest=$2
                    """,
                    attempt,
                    root,
                    RecallDigest(value)
                );
            else
                writer.Exec(
                    """
                    INSERT OR IGNORE INTO recall_deliveries
                    SELECT $0,id FROM recall_receipts WHERE root=$1 AND digest=$2 AND run=$3
                    """,
                    attempt,
                    root,
                    RecallDigest(value),
                    origin
                );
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
