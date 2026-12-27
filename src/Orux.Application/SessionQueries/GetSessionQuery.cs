using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record GetSessionQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class GetSessionHandler(
    ILedgerReader db,
    Catalog catalog,
    ISessionStateReader reader)
    : ISyncQueryHandler<GetSessionQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(GetSessionQuery message, CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<RunSession>.Success(reader.Get(catalog, message.Owner, message.Id)
                ?? throw new ApiError(404, "unknown_session"));
    }
}
