using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ClaimCommand(bool Foreground, bool? Discovery)
    : ICommand<(Run, string)?>;

internal sealed class ClaimHandler(
    IRunDispatchReader reader,
    IExecutionStore executionStore,
    IUsageStore usageStore,
    OperatingAllowance accounting,
    BudgetPolicy Budget,
    SessionCheckouts sessionCheckouts,
    Catalog Catalog,
    RunExpiry runExpiry,
    ExecutionLifecycle executionLifecycle)
    : ISyncCommandHandler<ClaimCommand, (Run, string)?>
{
    /// <inheritdoc />
    public Result<(Run, string)?> Handle(ClaimCommand message, CancellationToken cancellation)
    {
        runExpiry.ExpireExecutions();
        bool allowStart = !usageStore.HasOperatingHolds()
            || accounting.OpenForNewWork();
        if (reader.Next(message.Foreground, message.Discovery, allowStart) is not { } next
            || !Budget.ReleaseExecution(next.Run))
            return Result<(Run, string)?>.Success(null);
        sessionCheckouts.Acquire(next.Run.RunId);
        if (
            next.Run.State == "queued"
            || next.Run.State == "resuming"
            && (
                Catalog.DesignFor(next.Run.WorkflowVersion) != null
                || executionStore.HasUnconsumedCalls(next.Run.RunId)))
        {
            executionLifecycle.Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        executionStore.ClaimDispatch(next.Run.RunId);
        return Result<(Run, string)?>.Success(next);
    }
}
