using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record CreateSessionCommand(
    string Owner,
    string Workflow,
    string? DraftVersion,
    string? WorkspaceId,
    string? EnvironmentId)
    : ICommand<RunSession>;

internal sealed class CreateSessionHandler(LedgerSessions ledger)
    : ICommandHandler<CreateSessionCommand, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(CreateSessionCommand message, CancellationToken cancellation)
    {
        return Result<RunSession>.Success(ledger.NewSession(
            message.Owner,
            message.Workflow,
            message.DraftVersion,
            message.WorkspaceId,
            message.EnvironmentId));
    }
}
