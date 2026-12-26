namespace Orux.Application.RunCommands;

internal sealed record ExternalReadyCommand(string Run, string Value)
    : ICommand<int>;

internal sealed class ExternalReadyHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    EventIngressStore ledger)
    : ICommandHandler<ExternalReadyCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalReadyCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (executionTables.Runs.GetStateById(run) as string != "suspended")
            return Result<int>.Success(0);

        dispatchTables.External.UpdateExternalReady(run, message.Value);
        ledger.Runs.Change(run, "resuming");
        return Result<int>.Success(0);
    }
}
