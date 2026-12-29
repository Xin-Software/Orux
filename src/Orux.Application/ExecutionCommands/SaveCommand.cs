namespace Orux.Application.ExecutionCommands;

internal sealed record SaveCommand(
    string Run,
    long Expected,
    string Body,
    bool Observed)
    : ICommand<int>;

internal sealed class SaveHandler(
    IExecutionStore executionStore,
    IExecutionChanges changes,
    ICheckpointStore ledger)
    : ISyncCommandHandler<SaveCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(SaveCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        var checkpoint = new WorkflowCheckpoint(run, message.Expected, message.Body);
        if (!ledger.Save(checkpoint))
            throw new InvalidDataException("Concurrent workflow checkpoint.");
        if (message.Observed)
        {
            executionStore.ReplaceCheckpoint(run, DateTimeOffset.UtcNow.ToString("O"));
            changes.Changed(run);
        }
        return Result<int>.Success(1);
    }
}
