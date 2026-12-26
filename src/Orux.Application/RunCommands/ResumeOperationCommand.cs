namespace Orux.Application.RunCommands;

internal sealed record ResumeOperationCommand(string Run)
    : ICommand<int>;

internal sealed class ResumeOperationHandler(
    ExecutionTables executionTables,
    ExecutionLifecycle ledger)
    : ICommandHandler<ResumeOperationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ResumeOperationCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionTables.Runs.GetStateById(run)
            is string state && state is "suspended" or "running")
            ledger.Change(
                run,
                "resuming");
        return Result<int>.Success(0);
    }
}
