namespace Orux.Application.ResourceCommands;

internal sealed record RecordSelectionFallbackCommand(string Run)
    : ICommand<int>;

internal sealed class RecordSelectionFallbackHandler(
    LedgerStorage writer)
    : ISyncCommandHandler<RecordSelectionFallbackCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        RecordSelectionFallbackCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
