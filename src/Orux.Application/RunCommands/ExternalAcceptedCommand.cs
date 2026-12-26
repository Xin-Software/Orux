namespace Orux.Application.RunCommands;

internal sealed record ExternalAcceptedCommand(string Run, string Id)
    : ICommand<int>;

internal sealed class ExternalAcceptedHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : ICommandHandler<ExternalAcceptedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalAcceptedCommand message, CancellationToken cancellation)
    {
        dispatchTables.External.UpdateExternalAccepted(message.Run, message.Id);
        writer.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
