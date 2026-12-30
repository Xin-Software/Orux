namespace Orux.Application.RunCommands;

internal sealed record ExternalReadyCommand(string Run, string Value)
    : ICommand<int>;

internal sealed class ExternalReadyHandler(
    ExecutionLifecycle lifecycle,
    IDispatchStore dispatchStore,
    IExecutionStore executionStore)
    : ISyncCommandHandler<ExternalReadyCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalReadyCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run) != "suspended")
            return Result<int>.Success(0);

        dispatchStore.SetExternalValue(run, message.Value);
        lifecycle.Change(run, "resuming");
        return Result<int>.Success(0);
    }
}
