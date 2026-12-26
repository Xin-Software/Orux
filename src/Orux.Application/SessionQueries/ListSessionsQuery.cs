using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record ListSessionsQuery(string Owner, bool Archived)
    : IQuery<List<RunSession>>;

internal sealed class ListSessionsHandler(
    LedgerStorage db,
    SessionStore ledger)
    : IQueryHandler<ListSessionsQuery, List<RunSession>>
{
    /// <inheritdoc />
    public Result<List<RunSession>> Handle(
        ListSessionsQuery message,
        CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<List<RunSession>>.Success(ledger.Sessions.List(
                message.Owner,
                message.Archived).Select(r => ledger.ReadSession(r) with
                {
                    LatestRun = r.LatestWorkflow is null
                ? null
                : new SessionRunSummary(r.LatestWorkflow!, r.State, r.Created),
                }).ToList());
    }
}
