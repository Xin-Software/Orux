namespace Orux.Application.RunQueries;

internal sealed record WaitingQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class WaitingHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<WaitingQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(WaitingQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(
                executionTables.Invocations.ReadWaiting(message.Parent, message.Visit) != null);
    }
}
