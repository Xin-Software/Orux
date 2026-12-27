namespace Orux.Application.RunCommands;

internal sealed record ExternalFailedCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalFailedHandler(
    IExecutionStore executionStore,
    EventIngressStore ledger)
    : ISyncCommandHandler<ExternalFailedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalFailedCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run) != "suspended")
            return Result<int>.Success(0);

        executionStore.MarkExternalFailure(run);
        ledger.Runs.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
