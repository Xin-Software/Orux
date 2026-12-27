namespace Orux.Application.WorkflowQueries;

internal sealed record RevisionBodyQuery(string Version)
    : IQuery<string?>;

internal sealed class RevisionBodyHandler(
    IWorkflowReader workflowReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<RevisionBodyQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(RevisionBodyQuery message, CancellationToken cancellation)
    {
        string version = message.Version;
        lock (ledgerReader.Sync)
            return Result<string?>.Success(
                workflowReader.GetBodyByVersion(version) as string);
    }
}
