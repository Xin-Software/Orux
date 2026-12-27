namespace Orux.Application.RunQueries;

/// <summary>Requests permitted tasks data.</summary>
public sealed record PermittedTasksQuery(long Offset)
    : IQuery<object>;

internal sealed class PermittedTasksHandler(
    IBrainReader brainReader,
    ILedgerReader ledgerReader,
    DelegatedTasks ledger)
    : ISyncQueryHandler<PermittedTasksQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(PermittedTasksQuery message, CancellationToken cancellation)
    {
        long offset = message.Offset;
        lock (ledgerReader.Sync)
            return Result<object>.Success(
                ledger.Permits(brainReader.RequireBrain().Active.Version, offset));
    }
}
