using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record SettleReportedCommand(
    string Run,
    string Attempt,
    long? Input,
    long? Output,
    long? Cached,
    long? Reasoning,
    double? ElapsedMs,
    string? Finish,
    bool EstimatedInput,
    CacheWrites? Writes)
    : ICommand<bool>;

internal sealed class SettleReportedHandler(
    IUsageStore usageStore,
    IExecutionChanges changes,
    Catalog catalog)
    : ISyncCommandHandler<SettleReportedCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(SettleReportedCommand message, CancellationToken cancellation)
    {
        UsageAttempt attempt = usageStore.Load(message.Run, message.Attempt)
            ?? throw new InvalidOperationException("unknown_attempt");
        var report = new UsageReport(
            message.Input,
            message.Output,
            message.Cached,
            message.Reasoning,
            message.Writes?.Total,
            message.Writes?.Short,
            message.Writes?.Extended);
        if (!attempt.Reserved)
            return Result<bool>.Success(attempt.Replay(usageStore.Matches(attempt, report)));
        bool settled = usageStore.Save(
            attempt,
            report,
            message.EstimatedInput,
            message.ElapsedMs,
            message.Finish == null ? null : catalog.Secrets.Redact(message.Finish));
        changes.DescendantProjectionChanged(attempt.Run);
        return Result<bool>.Success(settled);
    }
}
