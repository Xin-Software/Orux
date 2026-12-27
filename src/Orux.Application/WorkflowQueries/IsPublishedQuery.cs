namespace Orux.Application.WorkflowQueries;

internal sealed record IsPublishedQuery(string Id, string Version)
    : IQuery<bool>;

internal sealed class IsPublishedHandler(
    IWorkflowReader workflowReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<IsPublishedQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(IsPublishedQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                workflowReader.IsPublished(message.Id, message.Version) != null);
    }
}
