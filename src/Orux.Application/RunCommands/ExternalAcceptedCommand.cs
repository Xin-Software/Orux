namespace Orux.Application.RunCommands;

internal sealed record ExternalAcceptedCommand(string Run, string Id)
    : ICommand<int>;

internal sealed class ExternalAcceptedHandler(
    IDispatchStore dispatchStore,
    LedgerStorage writer)
    : ICommandHandler<ExternalAcceptedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalAcceptedCommand message, CancellationToken cancellation)
    {
        dispatchStore.UpdateExternalAccepted(message.Run, message.Id);
        writer.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
