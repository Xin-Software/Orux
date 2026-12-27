namespace Orux.Application.WorkflowQueries;

internal sealed record DraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class DraftHandler(
    IWorkflowReader reader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<DraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    public Result<WorkflowDraft?> Handle(DraftQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (ledgerReader.Sync)
            return Result<WorkflowDraft?>.Success(reader.Draft(id));
    }
}
