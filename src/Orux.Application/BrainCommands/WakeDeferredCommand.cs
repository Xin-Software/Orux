namespace Orux.Application.BrainCommands;

internal sealed record WakeDeferredCommand(string Now)
    : ICommand<int>;

internal sealed class WakeDeferredHandler(BrainTables brainTables)
    : ICommandHandler<WakeDeferredCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(WakeDeferredCommand message, CancellationToken cancellation)
    {
        string now = message.Now;
        return Result<int>.Success(brainTables.BrainInbox.UpdateWakeDeferred(now));
    }
}
