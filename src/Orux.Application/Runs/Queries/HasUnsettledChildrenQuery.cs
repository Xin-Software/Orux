namespace Orux.Application.Runs.Queries;

internal sealed record HasUnsettledChildrenQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasUnsettledChildrenHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<HasUnsettledChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasUnsettledChildrenQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        return Result<bool>.Success(
            invocationData.HasUnsettledDescendants(parent));
    }
}
