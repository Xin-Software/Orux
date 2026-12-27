namespace Orux.Application.RunQueries;

internal sealed record ReadyQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class ReadyHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    WorkflowCalls ledger)
    : IQueryHandler<ReadyQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ReadyQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(ledger.Waiting(message.Parent, message.Visit)
                && executionReader.Ready(message.Parent, message.Visit) == null);
    }
}
