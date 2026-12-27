namespace Orux.Application.RunQueries;

internal sealed record HasCallsQuery(string Parent)
    : IQuery<bool>;

internal sealed class HasCallsHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<HasCallsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasCallsQuery message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        lock (ledgerReader.Sync)
            return Result<bool>.Success(executionReader.HasParent(parent) != null);
    }
}
