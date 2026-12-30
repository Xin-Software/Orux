using static Orux.Application.Conversations.FocusHistory;
using static Orux.Application.Documents.ReferenceCollection;

namespace Orux.Application.Documents.Commands;

/// <summary>Requests the research operation.</summary>
public sealed record ResearchCommand(
    string Run,
    BrainReceipt Item,
    string Interpretation)
    : ICommand<object>;

internal sealed class ResearchHandler(
    IDocumentStore documentStore,
    Catalog Catalog,
    ReferenceCollection ledger)
    : ISyncCommandHandler<ResearchCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ResearchCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string interpretation = message.Interpretation;
        RequireResearch(message.Item);
        SourceReference[] sources = ledger.ResearchSources(run, message.Item.RunId!);
        if ((long)documentStore.CountRun(run)! != sources.Length)
            return Result<object>.Success(new { status = "revoked" });
        if (sources.Length == 0)
        {
            bool available = documentStore.HasApprovedReferences();
            return Result<object>.Success(
                new { status = available ? "no_current_matches" : "unavailable" });
        }
        Catalog.Secrets.Reject(interpretation);
        documentStore.ReleaseReads(run);
        return Result<object>.Success(new
        {
            status = "found",
            sources,
            fullPage = sources.Length == 4,
            kind = "inference",
            interpretation = Excerpt(interpretation, 1200),
            truncated = interpretation.Length > 1200,
        });
    }
}
