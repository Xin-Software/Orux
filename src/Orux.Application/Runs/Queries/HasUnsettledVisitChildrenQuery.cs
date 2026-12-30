namespace Orux.Application.Runs.Queries;

internal sealed record HasUnsettledVisitChildrenQuery(
    string Parent,
    string Visit)
    : IQuery<bool>;

internal sealed class HasUnsettledVisitChildrenHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<HasUnsettledVisitChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        HasUnsettledVisitChildrenQuery message,
        CancellationToken cancellation)
    {
        return Result<bool>.Success(invocationData.HasUnsettledChildren(
            message.Parent,
            message.Visit));
    }
}
