using Orux.Core;

namespace Orux.Application.SessionCommands;

internal sealed record ContinueSessionCommand(
    string Owner,
    string Session,
    string Run)
    : ICommand<Run>;

internal sealed class ContinueSessionHandler(LedgerSessions ledger)
    : ICommandHandler<ContinueSessionCommand, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(ContinueSessionCommand message, CancellationToken cancellation)
    {
        return Result<Run>.Success(
            ledger.ReleaseBlocker(message.Owner, message.Session, message.Run));
    }
}
