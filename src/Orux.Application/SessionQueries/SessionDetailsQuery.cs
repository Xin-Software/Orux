using Orux.Core;

namespace Orux.Application.SessionQueries;

/// <summary>Reads session details.</summary>
public sealed record SessionDetailsQuery(string Owner, string Id)
    : IQuery<RunSession>;

internal sealed class SessionDetailsHandler(
    Catalog catalog,
    ISessionStateReader sessions)
    : ISyncQueryHandler<SessionDetailsQuery, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(SessionDetailsQuery message, CancellationToken cancellation)
    {
        return Result<RunSession>.Success(sessions.RequireSession(
            catalog,
            message.Owner,
            message.Id) with
        { BlockingRunId = sessions.ReadBlockingRun(message.Owner, message.Id) });
    }
}
