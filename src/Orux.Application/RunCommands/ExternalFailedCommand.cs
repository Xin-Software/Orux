namespace Orux.Application.RunCommands;

internal sealed record ExternalFailedCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalFailedHandler(
    ExecutionTables executionTables,
    EventIngressStore ledger)
    : ICommandHandler<ExternalFailedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalFailedCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionTables.Runs.GetStateById(run) as string != "suspended")
            return Result<int>.Success(0);

        executionTables.Runs.MarkExternalFailure(run);
        ledger.Runs.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
