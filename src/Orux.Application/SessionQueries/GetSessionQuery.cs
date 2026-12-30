using Orux.Core;

namespace Orux.Application.SessionQueries;

/// <summary>Reads session.</summary>
public sealed record GetSessionQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class GetSessionHandler(
    Catalog catalog,
    ISessionStateReader reader)
    : ISyncQueryHandler<GetSessionQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(GetSessionQuery message, CancellationToken cancellation)
    {
        return Result<RunSession>.Success(
            reader.RequireSession(catalog, message.Owner, message.Id));
    }
}

internal static class SessionLookup
{
    internal static RunSession RequireSession(
        this ISessionStateReader reader, Catalog catalog, string owner, string id) =>
        reader.Get(catalog, owner, id) ?? throw new ApiError(404, "unknown_session");
}
