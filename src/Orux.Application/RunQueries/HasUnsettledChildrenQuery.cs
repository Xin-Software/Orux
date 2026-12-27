namespace Orux.Application.RunQueries;

internal sealed record HasUnsettledChildrenQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasUnsettledChildrenHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<HasUnsettledChildrenQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasUnsettledChildrenQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(
                executionReader.HasUnsettledDescendants(parent));
    }
}
