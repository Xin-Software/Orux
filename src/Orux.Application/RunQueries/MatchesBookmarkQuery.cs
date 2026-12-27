namespace Orux.Application.RunQueries;

internal sealed record MatchesBookmarkQuery(
    string Parent,
    string Visit,
    string Bookmark)
    : IQuery<bool>;

internal sealed class MatchesBookmarkHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    WorkflowCalls ledger)
    : IQueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(MatchesBookmarkQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(!ledger.Waiting(parent, visit)
                ? executionReader.ReadMatchesBookmarkParent(
                    parent,
                    visit,
                    message.Bookmark) ==
                    null
                : executionReader.ReadMatchesBookmark(
                    parent,
                    visit,
                    message.Bookmark) != null);
    }
}
