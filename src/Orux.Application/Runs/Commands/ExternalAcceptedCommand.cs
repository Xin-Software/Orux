namespace Orux.Application.Runs.Commands;

internal sealed record ExternalAcceptedCommand(string Run, string Id)
    : ICommand<int>;

internal sealed class ExternalAcceptedHandler(
    IDispatchStore dispatchStore,
    IExecutionChanges changes)
    : ISyncCommandHandler<ExternalAcceptedCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ExternalAcceptedCommand message, CancellationToken cancellation)
    {
        dispatchStore.AcceptExternal(message.Run, message.Id);
        changes.Changed(message.Run);
        return Result<int>.Success(0);
    }
}
