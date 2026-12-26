using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record CancelRunCommand(string Owner, string Id)
    : ICommand<Run>;

internal sealed class CancelRunHandler(
    LedgerStorage writer,
    ActiveRunRegistry Active,
    LedgerRunLifecycle ledger)
    : ICommandHandler<CancelRunCommand, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(CancelRunCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        Run run = ledger.Get(message.Owner, id);
        if (run.State is "queued" or "running" or "resuming" or "suspended")
        {
            ledger.Change(id, run.State == "queued" ? "cancelled" : "cancelling");
            ledger.CloseInteraction(id, "cancelled");
        }
        Run result = ledger.Get(message.Owner, id);
        if (result.State == "cancelling")
            writer.AfterCommit(() => Active.Signal(id));
        return Result<Run>.Success(result);
    }
}
