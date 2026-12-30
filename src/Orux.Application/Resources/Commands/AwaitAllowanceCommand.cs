namespace Orux.Application.Resources.Commands;

internal sealed record AwaitAllowanceCommand(
    BrainReceipt Pending,
    Run Run,
    long Reset)
    : ICommand<bool>;

internal sealed class AwaitAllowanceHandler(
    IBrainStore brainStore,
    IUsageStore usageStore)
    : ISyncCommandHandler<AwaitAllowanceCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AwaitAllowanceCommand message, CancellationToken cancellation)
    {
        usageStore.AwaitAllowance(
            message.Run.RunId,
            message.Pending.EventId,
            message.Reset);
        return Result<bool>.Success(brainStore.DeferForAllowance(
                   message.Run.RunId,
                   DateTimeOffset.FromUnixTimeSeconds(message.Reset).ToString("O")));
    }
}
