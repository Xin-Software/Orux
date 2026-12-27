using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record PolicyCurrentQuery(Run Run)
    : IQuery<bool>;

internal sealed class PolicyCurrentHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    WorkflowCalls Calls,
    Catalog Catalog,
    LedgerToolOperations Tools)
    : IQueryHandler<PolicyCurrentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PolicyCurrentQuery message, CancellationToken cancellation)
    {
        Run run = message.Run;
        lock (ledgerReader.Sync)
        {
            if (!Calls.InvocationPolicyCurrent(run.RunId) || !(
                Catalog.Builtins.GetValueOrDefault(run.Workflow) == run.WorkflowVersion
                || Catalog.Known(run.WorkflowVersion)
            ))
                return Result<bool>.Success(false);
            if (!Tools.HasProviderSnapshot(run.RunId))
                return Result<bool>.Success(false);
            return Result<bool>.Success(
                executionReader.GetRevisionByRun(run.RunId) as string ==
                Catalog.RunPolicyRevision
                    && Tools.ProviderSnapshotCurrent(run.RunId));
        }
    }
}
