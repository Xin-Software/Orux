using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record SessionDetailsQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class SessionDetailsHandler(
    LedgerStorage writer,
    LedgerSessions ledger)
    : IQueryHandler<SessionDetailsQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(SessionDetailsQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<RunSession>.Success(ledger.Session(
                message.Owner,
                message.Id) with
            { BlockingRunId = ledger.BlockingRun(message.Owner, message.Id) });
    }
}
