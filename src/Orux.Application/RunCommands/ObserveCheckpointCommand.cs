namespace Orux.Application.RunCommands;

internal sealed record ObserveCheckpointCommand(
    string Run,
    string? Checkpoint)
    : ICommand<int>;

internal sealed class ObserveCheckpointHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<ObserveCheckpointCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ObserveCheckpointCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string? prior = executionStore.GetCheckpointByRun(run);
        if (prior == message.Checkpoint)
            return Result<int>.Success(0);

        executionStore.SetRemoteCheckpoint(run, message.Checkpoint);
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
