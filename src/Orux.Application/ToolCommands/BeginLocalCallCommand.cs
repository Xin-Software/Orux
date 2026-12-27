namespace Orux.Application.ToolCommands;

internal sealed record BeginLocalCallCommand(string Run, string? ToolName)
    : ICommand<string>;

internal sealed class BeginLocalCallHandler(LedgerToolOperations ledger)
    : ISyncCommandHandler<BeginLocalCallCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BeginLocalCallCommand message, CancellationToken cancellation)
    {
        return Result<string>.Success(ledger.AdmitLocalCall(message.Run, message.ToolName));
    }
}
