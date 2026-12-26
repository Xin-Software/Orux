namespace Orux.Application.RunQueries;

internal sealed record MatchesBookmarkQuery(
    string Parent,
    string Visit,
    string Bookmark)
    : IQuery<bool>;

internal sealed class MatchesBookmarkHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    WorkflowCalls ledger)
    : IQueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(MatchesBookmarkQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        lock (writer.Sync)
            return Result<bool>.Success(!ledger.Waiting(parent, visit)
                ? executionTables.Invocations.ReadMatchesBookmarkParent(
                    parent,
                    visit,
                    message.Bookmark) ==
                    null
                : executionTables.Invocations.ReadMatchesBookmark(
                    parent,
                    visit,
                    message.Bookmark) != null);
    }
}
