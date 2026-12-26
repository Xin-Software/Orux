namespace Orux.Application.RunQueries;

internal sealed record EventValueQuery(string Run)
    : IQuery<string>;

internal sealed class EventValueHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<EventValueQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(EventValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<string>.Success(executionTables.Inbox.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("Missing event receipt"));
    }
}
