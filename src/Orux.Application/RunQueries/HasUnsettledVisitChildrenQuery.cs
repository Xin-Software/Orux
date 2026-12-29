namespace Orux.Application.RunQueries;

internal sealed record HasUnsettledVisitChildrenQuery(
    string Parent,
    string Visit)
    : IQuery<bool>;

internal sealed class HasUnsettledVisitChildrenHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<HasUnsettledVisitChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        HasUnsettledVisitChildrenQuery message,
        CancellationToken cancellation)
    {
        return Result<bool>.Success(executionReader.HasUnsettledChildren(
            message.Parent,
            message.Visit));
    }
}
