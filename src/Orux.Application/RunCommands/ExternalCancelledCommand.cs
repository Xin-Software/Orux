namespace Orux.Application.RunCommands;

internal sealed record ExternalCancelledCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalCancelledHandler(
    IExecutionStore executionStore,
    LedgerStorage writer,
    EventIngressStore ledger)
    : ICommandHandler<ExternalCancelledCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalCancelledCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run) as string != "suspended")
            return Result<int>.Success(0);

        executionStore.MarkRemoteCancelled(run);
        writer.Changed(run);
        ledger.Runs.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
