namespace Orux.Application.Runs.Commands;

internal sealed record ClaimCommand(bool Foreground, bool? Discovery)
    : ICommand<(Run, string)?>;

internal sealed class ClaimHandler(
    IRunDispatchReader reader,
    IInvocationReader invocationData,
    IRunMetadataStore metadata,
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
                || invocationData.HasUnconsumedCalls(next.Run.RunId)))
        {
            executionLifecycle.Change(next.Run.RunId, "running");
            next.Run = next.Run with { State = "running" };
        }
        metadata.ClaimDispatch(next.Run.RunId);
        return Result<(Run, string)?>.Success(next);
    }
}

/// <summary>Dispatches Claim requests.</summary>
public static class ClaimCommandExtensions
{
    /// <summary>Claims one eligible run.</summary>
    public static (Run Run, string Prompt)? Next(this ICommandBus commands) =>
        commands.Send<ClaimCommand, (Run, string)?>(new(false, null)).Require();

    /// <summary>Claims foreground work only.</summary>
    public static (Run Run, string Prompt)? NextForeground(this ICommandBus commands) =>
        commands.Send<ClaimCommand, (Run, string)?>(new(true, false)).Require();
}
