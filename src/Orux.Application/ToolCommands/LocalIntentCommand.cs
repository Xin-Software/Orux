namespace Orux.Application.ToolCommands;

internal sealed record LocalIntentCommand(string Run, string Call)
    : ICommand<int>;

internal sealed class LocalIntentHandler(LedgerToolOperations ledger)
    : ISyncCommandHandler<LocalIntentCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(LocalIntentCommand message, CancellationToken cancellation)
    {
        return Result<int>.Success(ledger.DispatchLocalCall(message.Run, message.Call));
    }
}
