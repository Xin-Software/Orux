using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record ChildSessionsCommand(
    string Owner,
    string Parent,
    string? Close)
    : ICommand<object>;

internal sealed class ChildSessionsHandler(
    SessionTables sessionTables,
    LedgerSessions ledger)
    : ICommandHandler<ChildSessionsCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ChildSessionsCommand message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        ledger.Session(message.Owner, parent);
        if (message.Close != null)
        {
            string child =
                sessionTables.ChildSessions.ReadChildSessionsSession(
                    parent,
                    message.Close) as string
                ?? throw new ApiError(404, "unknown_child_session");
            if (
                sessionTables.ChildSessions.ReadChildSessions(child, parent) != null
            )
                throw new ApiError(409, "child_session_busy");
            sessionTables.ChildSessions.UpdateChildSessions(child);
        }
        return Result<object>.Success(
            sessionTables.ChildSessions.ChildSessions(parent).Select(r => new
            {
                name = r.Name,
                sessionId = r.Session,
                closed = r.Closed,
                environmentId = r.Environment,
            }).ToList());
    }
}
