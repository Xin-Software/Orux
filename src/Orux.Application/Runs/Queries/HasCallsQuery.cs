namespace Orux.Application.Runs.Queries;

internal sealed record HasCallsQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasCallsHandler(
    IInvocationReader invocationData)
    : ISyncQueryHandler<HasCallsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasCallsQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        return Result<bool>.Success(invocationData.HasParent(parent));
    }
}
