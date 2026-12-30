namespace Orux.Application.Runs.Commands;

internal sealed record ReceiveEventCommand(
    string Id,
    string Run,
    string Value,
    string Digest)
    : ICommand<int>;

internal sealed class ReceiveEventHandler(
    ExecutionLifecycle lifecycle,
    IExternalOperationStore externalData,
    IRunMetadataReader metadata,
    IExecutionChanges changes)
    : ISyncCommandHandler<ReceiveEventCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReceiveEventCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (externalData.ReadReceiveEventInbox(message.Id) is string previous)
        {
            if (message.Digest != previous)
                throw new ApiError(409, "event_conflict");
            return Result<int>.Success(0);
        }
        string? state = metadata.ReadReceiveEventRuns(run);
        if (state == null)
            throw new ApiError(404, "unknown_event_target");
        if (state is not ("queued" or "running" or "suspended")
            || externalData.GetEventByRun(run) != null)
            throw new ApiError(409, "event_target_closed");
        externalData.ReceiveEvent(message.Id, run, message.Value, message.Digest);
        changes.Changed(run);
        if (state == "suspended")
            lifecycle.Change(run, "resuming");
        return Result<int>.Success(0);
    }
}
