namespace Orux.Application.RunQueries;

internal sealed record HasCallsQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasCallsHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<HasCallsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasCallsQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Invocations.HasParent(parent) != null);
    }
}
