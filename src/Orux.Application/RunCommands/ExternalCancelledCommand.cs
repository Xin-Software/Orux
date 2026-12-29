namespace Orux.Application.RunCommands;

internal sealed record ExternalCancelledCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalCancelledHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    EventIngressStore ledger)
    : ISyncCommandHandler<ExternalCancelledCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalCancelledCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run) != "suspended")
            return Result<int>.Success(0);

        executionStore.MarkRemoteCancelled(run);
        changes.Changed(run);
        ledger.Runs.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
