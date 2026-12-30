namespace Orux.Application.Runs.Commands;

internal sealed record ExternalCancelledCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalCancelledHandler(
    ExecutionLifecycle lifecycle,
    IRunMetadataStore metadata,
    IExecutionChanges changes)
    : ISyncCommandHandler<ExternalCancelledCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalCancelledCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (metadata.GetStateById(run) != "suspended")
            return Result<int>.Success(0);

        metadata.MarkRemoteCancelled(run);
        changes.Changed(run);
        lifecycle.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
