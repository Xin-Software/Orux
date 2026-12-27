using static Orux.Application.Ledger.ReferenceCollection;
using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the research operation.</summary>
public sealed record ResearchCommand(
    string Run,
    BrainReceipt Item,
    string Interpretation)
    : ICommand<object>;

internal sealed class ResearchHandler(
    DocumentTables documentTables,
    Catalog Catalog,
    ReferenceCollection ledger)
    : ICommandHandler<ResearchCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ResearchCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string interpretation = message.Interpretation;
        RequireResearch(message.Item);
        SourceReference[] sources = ledger.ResearchSources(run, message.Item.RunId!);
        if ((long)documentTables.ReferenceReads.CountRun(run)! != sources.Length)
            return Result<object>.Success(new { status = "revoked" });
        if (sources.Length == 0)
        {
            object? any = documentTables.ApprovedReferences.ReadResearch();
            return Result<object>.Success(
                new { status = any == null ? "unavailable" : "no_current_matches" });
        }
        Catalog.Secrets.Reject(interpretation);
        documentTables.ReferenceReads.UpdateResearch(run);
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
