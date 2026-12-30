namespace Orux.Application.Runs.Queries;

internal sealed record MatchesBookmarkQuery(
    string Parent,
    string Visit,
    string Bookmark)
    : IQuery<bool>;

internal sealed class MatchesBookmarkHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(MatchesBookmarkQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        return Result<bool>.Success(!invocationData.IsWaiting(parent, visit)
            ? !invocationData.HasParentBookmark(
                parent,
                visit,
                message.Bookmark)
            : invocationData.MatchesBookmark(
                parent,
                visit,
                message.Bookmark));
    }
}
