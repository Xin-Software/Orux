using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record ListSessionsQuery(string Owner, bool Archived)
    : IQuery<List<RunSession>>;

internal sealed class ListSessionsHandler(
    ILedgerReader db,
    Catalog catalog,
    ISessionStateReader reader)
    : ISyncQueryHandler<ListSessionsQuery, List<RunSession>>
{
    /// <inheritdoc />
    public Result<List<RunSession>> Handle(
        ListSessionsQuery message,
        CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<List<RunSession>>.Success(reader.List(
                catalog,
                message.Owner,
                message.Archived));
    }
}
