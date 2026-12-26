using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record GetSessionQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class GetSessionHandler(
    LedgerStorage db,
    SessionStore ledger)
    : IQueryHandler<GetSessionQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(GetSessionQuery message, CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<RunSession>.Success(ledger.Sessions.Session(message.Owner, message.Id)
                .Select(ledger.ReadSession).SingleOrDefault()
                    ?? throw new ApiError(404, "unknown_session"));
    }
}
