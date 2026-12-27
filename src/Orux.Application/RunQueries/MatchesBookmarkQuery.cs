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
    : ISyncQueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(MatchesBookmarkQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(!ledger.Waiting(parent, visit)
                ? !executionReader.HasParentBookmark(
                    parent,
                    visit,
                    message.Bookmark)
                : executionReader.MatchesBookmark(
                    parent,
                    visit,
                    message.Bookmark));
    }
}
