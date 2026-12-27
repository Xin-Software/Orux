namespace Orux.Application.ResourceCommands;

internal sealed record AwaitAllowanceCommand(
    BrainReceipt Pending,
    Run Run,
    long Reset)
    : ICommand<bool>;

internal sealed class AwaitAllowanceHandler(
    IBrainStore brainStore,
    IUsageStore usageStore)
    : ICommandHandler<AwaitAllowanceCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AwaitAllowanceCommand message, CancellationToken cancellation)
    {
        usageStore.InsertAwaitAllowance(
            message.Run.RunId,
            message.Pending.EventId,
            message.Reset);
        return Result<bool>.Success(brainStore.UpdateAwaitAllowance(
                   message.Run.RunId,
                   DateTimeOffset.FromUnixTimeSeconds(message.Reset).ToString("O")) == 1);
    }
}
