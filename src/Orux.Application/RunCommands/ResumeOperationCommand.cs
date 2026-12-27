namespace Orux.Application.RunCommands;

internal sealed record ResumeOperationCommand(string Run)
    : ICommand<int>;

internal sealed class ResumeOperationHandler(
    IExecutionStore executionStore,
    ExecutionLifecycle ledger)
    : ISyncCommandHandler<ResumeOperationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ResumeOperationCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionStore.GetStateById(run)
            is string state && state is "suspended" or "running")
            ledger.Change(
                run,
                "resuming");
        return Result<int>.Success(0);
    }
}
