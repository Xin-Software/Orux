namespace Orux.Application.Records.Commands;

internal sealed record CompleteCommand(
    string Run,
    string Visit,
    string Body)
    : ICommand<bool>;

internal sealed class CompleteHandler(
    ExecutionLifecycle lifecycle,
    ICheckpointStore checkpointStore,
    IRunMetadataReader metadata)
    : ISyncCommandHandler<CompleteCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CompleteCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        bool inserted = checkpointStore.TryRecordReceipt(run, message.Visit, message.Body);
        if (inserted && metadata.GetStateById(run) is "suspended")
            lifecycle.Change(run, "resuming");
        return Result<bool>.Success(inserted);
    }
}
