namespace Orux.Application.RunQueries;

internal sealed record HasUnsettledChildrenQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasUnsettledChildrenHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<HasUnsettledChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasUnsettledChildrenQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        lock (writer.Sync)
            return Result<bool>.Success(
                executionTables.Invocations.ReadHasUnsettledChildrenAncestor(parent) != null);
    }
}
