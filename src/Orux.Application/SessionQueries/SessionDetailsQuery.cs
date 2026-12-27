namespace Orux.Application.SessionQueries;

internal sealed record SessionDetailsQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class SessionDetailsHandler(
    ILedgerReader ledgerReader,
    LedgerSessions ledger)
    : ISyncQueryHandler<SessionDetailsQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(SessionDetailsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<RunSession>.Success(ledger.Session(
                message.Owner,
                message.Id) with
            { BlockingRunId = ledger.BlockingRun(message.Owner, message.Id) });
    }
}
