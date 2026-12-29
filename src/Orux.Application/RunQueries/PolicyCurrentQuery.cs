using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record PolicyCurrentQuery(Run Run)
    : IQuery<bool>;

internal sealed class PolicyCurrentHandler(
    IExecutionReader executionReader,
    IWorkflowCallsProjection Calls,
    Catalog Catalog,
    IToolOperationsProjection Tools)
    : ISyncQueryHandler<PolicyCurrentQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PolicyCurrentQuery message, CancellationToken cancellation)
    {
        Run run = message.Run;
        if (!Calls.InvocationPolicyCurrent(run.RunId) || !(
            Catalog.Builtins.GetValueOrDefault(run.Workflow) == run.WorkflowVersion
            || Catalog.Known(run.WorkflowVersion)
        ))
            return Result<bool>.Success(false);
        if (!Tools.HasProviderSnapshot(run.RunId))
            return Result<bool>.Success(false);
        return Result<bool>.Success(
            executionReader.GetRevisionByRun(run.RunId) ==
            Catalog.RunPolicyRevision
                && Tools.ProviderSnapshotCurrent(run.RunId));
    }
}
