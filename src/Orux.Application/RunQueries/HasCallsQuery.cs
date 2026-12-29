namespace Orux.Application.RunQueries;

internal sealed record HasCallsQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasCallsHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<HasCallsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasCallsQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        return Result<bool>.Success(executionReader.HasParent(parent));
    }
}
