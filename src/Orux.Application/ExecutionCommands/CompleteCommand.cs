namespace Orux.Application.ExecutionCommands;

internal sealed record CompleteCommand(
    string Run,
    string Visit,
    string Body)
    : ICommand<bool>;

internal sealed class CompleteHandler(
    ExecutionLifecycle lifecycle,
    ICheckpointStore checkpointStore,
    IExecutionStore executionStore)
    : ISyncCommandHandler<CompleteCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CompleteCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        bool inserted = checkpointStore.TryRecordReceipt(run, message.Visit, message.Body);
        if (inserted && executionStore.GetStateById(run) is "suspended")
            lifecycle.Change(run, "resuming");
        return Result<bool>.Success(inserted);
    }
}
