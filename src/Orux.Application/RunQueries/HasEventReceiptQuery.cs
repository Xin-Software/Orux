namespace Orux.Application.RunQueries;

internal sealed record HasEventReceiptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasEventReceiptHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<HasEventReceiptQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasEventReceiptQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<bool>.Success(executionTables.Inbox.GetEventByRun(run) != null);
    }
}
