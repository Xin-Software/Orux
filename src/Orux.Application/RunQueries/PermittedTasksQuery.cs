namespace Orux.Application.RunQueries;

/// <summary>Requests permitted tasks data.</summary>
public sealed record PermittedTasksQuery(long Offset)
    : IQuery<object>;

internal sealed class PermittedTasksHandler(
    BrainStore brainStore,
    LedgerStorage writer,
    DelegatedTasks ledger)
    : IQueryHandler<PermittedTasksQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PermittedTasksQuery message, CancellationToken cancellation)
    {
        long offset = message.Offset;
        lock (writer.Sync)
            return Result<object>.Success(
                ledger.Permits(brainStore.RequireBrain().Active.Version, offset));
    }
}
