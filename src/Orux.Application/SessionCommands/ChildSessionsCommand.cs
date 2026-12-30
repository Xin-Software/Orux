using Orux.Core;

namespace Orux.Application.SessionCommands;

/// <summary>Lists child sessions and optionally closes one.</summary>
public sealed record ChildSessionsCommand(
    string Owner,
    string Parent,
    string? Close)
    : ICommand<object>;

internal sealed class ChildSessionsHandler(
    ISessionStateStore sessionStore,
    ISessionStateReader reader,
    Catalog catalog)
    : ISyncCommandHandler<ChildSessionsCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ChildSessionsCommand message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        _ = reader.RequireSession(catalog, message.Owner, parent);
        if (message.Close != null)
        {
            string child =
                sessionStore.ReadChildSessionsSession(
                    parent,
                    message.Close)
                ?? throw new ApiError(404, "unknown_child_session");
            if (
                sessionStore.HasDependants(child, parent)
            )
                throw new ApiError(409, "child_session_busy");
            sessionStore.CloseChild(child);
        }
        return Result<object>.Success(
            sessionStore.ChildSessions(parent).Select(r => new
            {
                name = r.Name,
                sessionId = r.Session,
                closed = r.Closed,
                environmentId = r.Environment,
            }).ToList());
    }
}
