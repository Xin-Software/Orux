namespace Orux.Application.RunQueries;

internal sealed record ReadyQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class ReadyHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    WorkflowCalls ledger)
    : IQueryHandler<ReadyQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(ReadyQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(ledger.Waiting(message.Parent, message.Visit)
                && executionTables.Invocations.Ready(message.Parent, message.Visit) == null);
    }
}
