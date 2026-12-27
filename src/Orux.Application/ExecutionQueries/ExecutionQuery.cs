using System.Text.Json;
using Orux.Core;

namespace Orux.Application.ExecutionQueries;

internal sealed record ExecutionQuery(string Owner, string Id)
    : IQuery<ExecutionRecord>;

internal sealed class ExecutionHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerBlockState Blocks,
    LedgerAccounting accounting,
    LedgerExecutionRecords ledger)
    : ISyncQueryHandler<ExecutionQuery, ExecutionRecord>
{
    /// <inheritdoc />
    public Result<ExecutionRecord> Handle(
        ExecutionQuery message,
        CancellationToken cancellationToken)
    {
        string id = message.Id;
        lock (ledgerReader.Sync)
        {
            Run run = ledger.Runs.Get(message.Owner, id);
            (string Updated, string? Checkpoint, string? Parent, string? Visit) metadata =
                executionReader.Execution(id)
                    .Select(r => (r.Updated, r.CheckpointAt, r.Parent, r.Visit)).Single();
            string? terminal = Blocks.BlockValue(id, "reply.operation");
            OperationalValue<JsonElement>? operation = terminal == null
                ? (OperationalValue<JsonElement>?)null
                : JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
                    terminal,
                    WorkflowDesign.Json);
            string? resultCase = operation switch
            {
                OperationalFailure => "failure",
                OperationalCancelled => "cancelled",
                _ => run.State == "completed" ? "success" : null
            };
            JsonElement? failure = operation is OperationalFailure failed
                ? JsonSerializer.SerializeToElement(failed, JsonSerializerOptions.Web)
                : null;
            JsonElement? cancellation = operation is OperationalCancelled cancelled
                ? JsonSerializer.SerializeToElement(cancelled, JsonSerializerOptions.Web)
                : null;
            return Result<ExecutionRecord>.Success(new(
                id,
                run.Workflow,
                run.WorkflowVersion,
                run.State,
                run.CreatedAt,
                metadata.Updated,
                metadata.Checkpoint,
                metadata.Parent,
                metadata.Visit,
                run.Outcome,
                run.Result,
                run.Reason,
                accounting.UsageForRun(id),
                resultCase,
                failure,
                cancellation));
        }
    }
}
