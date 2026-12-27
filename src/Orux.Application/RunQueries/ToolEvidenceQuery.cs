using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record ToolEvidenceQuery(
    string Owner,
    string Run,
    string Invocation)
    : IQuery<ToolValueEvidence>;

internal sealed class ToolEvidenceHandler(
    IDispatchReader dispatchReader,
    ILedgerReader ledgerReader,
    LedgerExecutionRecords ledger)
    : ISyncQueryHandler<ToolEvidenceQuery, ToolValueEvidence>
{
    /// <inheritdoc />
    public Result<ToolValueEvidence> Handle(
        ToolEvidenceQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<ToolValueEvidence>.Success(
                dispatchReader.ToolEvidence(message.Run, message.Invocation)
                .Select(r => new ToolValueEvidence(
                    message.Invocation,
                    r.EvidenceAvailability,
                    r.Result is null ? null : JsonSerializer.Deserialize<JsonElement>(
                        r.Result!))).SingleOrDefault() ?? throw new ApiError(
                            404,
                            "unknown_tool_invocation"));
        }
    }
}
