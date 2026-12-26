using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record LabelCommand(
    string Owner,
    string Id,
    string? Title,
    bool? Archived)
    : ICommand<RunSession>;

internal sealed class LabelHandler(Catalog catalog, SessionStore ledger)
    : ICommandHandler<LabelCommand, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(LabelCommand message, CancellationToken cancellation)
    {
        RunSession next = ledger.Get(
            message.Owner,
            message.Id).WithLabel(message.Title, message.Archived, catalog.Secrets);
        ledger.Sessions.SetLabel(message.Id, next.Title, next.Archived);
        return Result<RunSession>.Success(next);
    }
}
