namespace Orux.Application.RunQueries;

internal sealed record HasUnsettledVisitChildrenQuery(
    string Parent,
    string Visit)
    : IQuery<bool>;

internal sealed class HasUnsettledVisitChildrenHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<HasUnsettledVisitChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        HasUnsettledVisitChildrenQuery message,
        CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Invocations.ReadHasUnsettledChildren(
                message.Parent,
                message.Visit) != null);
    }
}
