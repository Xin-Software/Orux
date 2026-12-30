namespace Orux.Application.Runs.Commands;

internal sealed record ObserveCheckpointCommand(
    string Run,
    string? Checkpoint)
    : ICommand<int>;

internal sealed class ObserveCheckpointHandler(
    IRunMetadataStore metadata,
    IExecutionChanges changes)
    : ISyncCommandHandler<ObserveCheckpointCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ObserveCheckpointCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string? prior = metadata.GetCheckpointByRun(run);
        if (prior == message.Checkpoint)
            return Result<int>.Success(0);

        metadata.SetRemoteCheckpoint(run, message.Checkpoint);
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
