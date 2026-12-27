namespace Orux.Application.RunQueries;

internal sealed record HasUnsettledVisitChildrenQuery(
    string Parent,
    string Visit)
    : IQuery<bool>;

internal sealed class HasUnsettledVisitChildrenHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<HasUnsettledVisitChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(
        HasUnsettledVisitChildrenQuery message,
        CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(executionReader.ReadHasUnsettledChildren(
                message.Parent,
                message.Visit) != null);
    }
}
