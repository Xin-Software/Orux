namespace Orux.Application.Resources.Commands;

internal sealed record RecordSelectionFallbackCommand(string Run)
    : ICommand<int>;

internal sealed class RecordSelectionFallbackHandler(
    IExecutionChanges changes)
    : ISyncCommandHandler<RecordSelectionFallbackCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        RecordSelectionFallbackCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
