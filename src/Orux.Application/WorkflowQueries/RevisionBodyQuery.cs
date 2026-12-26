namespace Orux.Application.WorkflowQueries;

internal sealed record RevisionBodyQuery(string Version)
    : IQuery<string?>;

internal sealed class RevisionBodyHandler(
    WorkflowTables workflowTables,
    LedgerStorage writer)
    : IQueryHandler<RevisionBodyQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(RevisionBodyQuery message, CancellationToken cancellation)
    {
        string version = message.Version;
        lock (writer.Sync)
            return Result<string?>.Success(
                workflowTables.WorkflowRevisions.GetBodyByVersion(version) as string);
    }
}
