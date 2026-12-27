namespace Orux.Application.RunCommands;

internal sealed record ExternalReadyCommand(string Run, string Value)
    : ICommand<int>;

internal sealed class ExternalReadyHandler(
    IDispatchStore dispatchStore,
    IExecutionStore executionStore,
    EventIngressStore ledger)
    : ICommandHandler<ExternalReadyCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalReadyCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run) as string != "suspended")
            return Result<int>.Success(0);

        dispatchStore.UpdateExternalReady(run, message.Value);
        ledger.Runs.Change(run, "resuming");
        return Result<int>.Success(0);
    }
}
