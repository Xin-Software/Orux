namespace Orux.Application.Runs.Queries;

internal sealed record PolicyCurrentQuery(Run Run)
    : IQuery<bool>;

internal sealed class PolicyCurrentHandler(
    IRunMetadataReader metadata,
    WorkflowPolicyReader Calls,
    Catalog Catalog,
    ToolOperationsReader Tools)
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
            metadata.GetRevisionByRun(run.RunId) ==
            Catalog.RunPolicyRevision
                && Tools.ProviderSnapshotCurrent(run.RunId));
    }
}

/// <summary>Dispatches PolicyCurrent requests.</summary>
public static class PolicyCurrentQueryExtensions
{
    /// <summary>Reads the PolicyCurrent projection.</summary>
    public static bool PolicyCurrent(this IQueryBus queries, Run run) =>
        queries.Get<PolicyCurrentQuery, bool>(new(run)).Require();
}
