namespace Orux.Application.WorkflowQueries;

internal sealed record DraftIdsQuery()
    : IQuery<List<string>>;

internal sealed class DraftIdsHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<DraftIdsQuery, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(DraftIdsQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<List<string>>.Success(workflowTables.WorkflowDrafts.DraftIds());
    }
}
