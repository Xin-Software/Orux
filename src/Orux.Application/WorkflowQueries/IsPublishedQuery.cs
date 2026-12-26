namespace Orux.Application.WorkflowQueries;

internal sealed record IsPublishedQuery(string Id, string Version)
    : IQuery<bool>;

internal sealed class IsPublishedHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<IsPublishedQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsPublishedQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(
                workflowTables.WorkflowHistory.IsPublished(message.Id, message.Version) != null);
    }
}
