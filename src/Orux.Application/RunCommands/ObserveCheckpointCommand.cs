namespace Orux.Application.RunCommands;

internal sealed record ObserveCheckpointCommand(
    string Run,
    string? Checkpoint)
    : ICommand<int>;

internal sealed class ObserveCheckpointHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : ICommandHandler<ObserveCheckpointCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ObserveCheckpointCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string? prior = executionTables.Runs.GetCheckpointByRun(run) as string;
        if (prior == message.Checkpoint)
            return Result<int>.Success(0);

        executionTables.Runs.SetRemoteCheckpoint(run, message.Checkpoint);
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
