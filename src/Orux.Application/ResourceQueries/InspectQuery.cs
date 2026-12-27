using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record InspectQuery(string Run, string Section)
    : IQuery<object>;

internal sealed class InspectHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerExecutionRecords ledger)
    : IQueryHandler<InspectQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(InspectQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string section = message.Section;
        lock (ledgerReader.Sync)
        {
            string owner = executionReader.GetOwnerById(run) as string ?? throw new ApiError(
                404,
                "unknown_run");
            Evidence snapshot = ledger.Snapshot(run);
            object records = section switch
            {
                "trace" => ledger.Occurrences(owner, run, limit: 16),
                "tools" => ledger.ToolInvocations(owner, run),
                "metrics" => ledger.Metrics(owner, run),
                "usage" => snapshot.Usage,
                "budget" => snapshot.RemainingCalls,
                "history" => ledger.History(owner, ledger.Runs.Get(owner, run).Workflow, 8),
                _ => throw new ApiError(422, "unknown_evidence_section")
            };
            return Result<object>.Success(
                new { snapshot.RecordRevision, snapshot.Incomplete, section, records });
        }
    }
}
