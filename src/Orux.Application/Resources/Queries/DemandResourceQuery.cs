using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.Resources.Queries;

internal sealed record DemandResourceQuery(
    string Run,
    string Type,
    string Id)
    : IQuery<Unit>;

internal sealed class DemandResourceHandler(ResourceAccessReader reader)
    : ISyncQueryHandler<DemandResourceQuery, Unit>
{
    /// <inheritdoc />
    public Result<Unit> Handle(
        DemandResourceQuery message,
        CancellationToken cancellation) =>
        Result<Unit>.Success(reader.Read(message));
}

internal sealed class ResourceAccessReader(
    WorkflowPolicyReader calls,
    IRunMetadataReader metadata,
    Catalog Catalog,
    ToolOperationsReader ledger)
{
    internal Unit Read(DemandResourceQuery message)
    {
        string run = message.Run;
        string owner = metadata.GetOwnerById(run)
            ?? throw new InvalidOperationException("unknown_run");
        string key = message.Type + "/" + message.Id;
        (string Run, string Block, string Visit)? active = Catalog.CurrentBlock.Value;
        if (!calls.InvocationPolicyCurrent(run) || !Catalog.Permits(owner, key)
            || ledger.ScopeDenies(run, "", key) || ActiveScopeDenies())
            throw Denied();
        if (message.Type == "provider" && !ledger.SnapshotPermits(run, message.Id))
            throw Denied();

        bool ActiveScopeDenies() =>
            active?.Run == run && ledger.ScopeDenies(run, active.Value.Block, key);

        return default;
    }
}
