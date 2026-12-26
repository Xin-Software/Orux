using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record AwaitAllowanceCommand(
    BrainReceipt Pending,
    Run Run,
    long Reset)
    : ICommand<bool>;

internal sealed class AwaitAllowanceHandler(
    BrainTables brainTables,
    UsageTables usageTables)
    : ICommandHandler<AwaitAllowanceCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(AwaitAllowanceCommand message, CancellationToken cancellation)
    {
        usageTables.BudgetWaits.InsertAwaitAllowance(
            message.Run.RunId,
            message.Pending.EventId,
            message.Reset);
        return Result<bool>.Success(brainTables.BrainInbox.UpdateAwaitAllowance(
                   message.Run.RunId,
                   DateTimeOffset.FromUnixTimeSeconds(message.Reset).ToString("O")) == 1);
    }
}
