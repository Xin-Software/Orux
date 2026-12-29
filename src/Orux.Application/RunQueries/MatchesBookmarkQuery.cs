namespace Orux.Application.RunQueries;

internal sealed record MatchesBookmarkQuery(
    string Parent,
    string Visit,
    string Bookmark)
    : IQuery<bool>;

internal sealed class MatchesBookmarkHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(MatchesBookmarkQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        return Result<bool>.Success(!executionReader.IsWaiting(parent, visit)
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
