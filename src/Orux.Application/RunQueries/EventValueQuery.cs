namespace Orux.Application.RunQueries;

internal sealed record EventValueQuery(string Run)
    : IQuery<string>;

internal sealed class EventValueHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<EventValueQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(EventValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<string>.Success(executionReader.GetValueByRun(run) as string
                ?? throw new InvalidOperationException("Missing event receipt"));
    }
}
