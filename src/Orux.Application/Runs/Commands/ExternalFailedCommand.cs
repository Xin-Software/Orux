namespace Orux.Application.Runs.Commands;

internal sealed record ExternalFailedCommand(string Run)
    : ICommand<int>;

internal sealed class ExternalFailedHandler(
    ExecutionLifecycle lifecycle,
    IRunMetadataStore metadata)
    : ISyncCommandHandler<ExternalFailedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalFailedCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (metadata.GetStateById(run) != "suspended")
            return Result<int>.Success(0);

        metadata.MarkExternalFailure(run);
        lifecycle.Change(run, "cancelling");
        return Result<int>.Success(0);
    }
}
