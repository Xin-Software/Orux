using Orux.Core;

namespace Orux.Application.BrainQueries;

/// <summary>Requests library draft data.</summary>
public sealed record LibraryDraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class LibraryDraftHandler(
    ILedgerReader ledgerReader,
    IWorkflowDefinitions Definitions)
    : ISyncQueryHandler<LibraryDraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    public Result<WorkflowDraft?> Handle(LibraryDraftQuery message, CancellationToken cancellation)
    {
        string id = message.Id;
        lock (ledgerReader.Sync)
            return Result<WorkflowDraft?>.Success(Definitions.Draft(id));
    }
}
