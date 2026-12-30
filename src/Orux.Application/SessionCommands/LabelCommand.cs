using Orux.Core;

namespace Orux.Application.SessionCommands;

/// <summary>Updates the session title and archive state.</summary>
public sealed record LabelCommand(
    string Owner,
    string Id,
    string? Title,
    bool? Archived)
    : ICommand<RunSession>;

internal sealed class LabelHandler(Catalog catalog, ISessionStateStore store)
    : ISyncCommandHandler<LabelCommand, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(LabelCommand message, CancellationToken cancellation)
    {
        Session session = store.Load(message.Owner, message.Id)
            ?? throw new ApiError(404, "unknown_session");
        Session next = session.Relabel(message.Title, message.Archived)
            ?? throw new ApiError(422, "invalid_session_title");
        if (message.Title != null)
            catalog.Secrets.Reject(message.Title);
        store.Save(next);
        return Result<RunSession>.Success(store.Get(catalog, message.Owner, message.Id)!);
    }
}
