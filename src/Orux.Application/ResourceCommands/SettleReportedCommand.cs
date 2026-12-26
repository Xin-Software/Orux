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
    UsageStore usageStore,
    LedgerStorage writer,
    Catalog catalog)
    : ICommandHandler<SettleReportedCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(SettleReportedCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string attempt = message.Attempt;
        long? input = message.Input;
        long? output = message.Output;
        long? cached = message.Cached;
        long? reasoning = message.Reasoning;
        CacheWrites? writes = message.Writes;
        string prior = usageStore.Attempts.ReadSettleReportedState(run, attempt) as string
        ?? throw new InvalidOperationException("unknown_attempt");
        if (prior != "reserved")
        {
            object? identical = usageStore.Attempts.ReadSettleReported(
                                attempt,
                                input,
                                output,
                                cached,
                                reasoning,
                                writes?.Total,
                                writes?.Short,
                                writes?.Extended);
            if (identical == null)
                throw new InvalidOperationException("settlement_conflict");
            return Result<bool>.Success(prior == "settled");
        }
        if (usageStore.WeeklyCharges.ReadSettleReported(attempt, input, output) != null)
            throw new InvalidOperationException("settlement_conflict");
        usageStore.Report(attempt, cached, reasoning, writes);
        bool settled = usageStore.Attempts.UpdateSettleReportedInput(
                       run,
                       attempt,
                       input,
                       output,
                       cached,
                       reasoning,
                       message.EstimatedInput
                           && usageStore.WeeklyCharges.HasAttempt(attempt) == null) == 1;
        if (!settled)
            usageStore.Attempts.UpdateSettleReportedState(run, attempt, input, output);
        usageStore.Attempts.UpdateSettleReported(
            run,
            attempt,
            settled ? DateTimeOffset.UtcNow.ToString("O") : null,
            message.ElapsedMs,
            message.Finish == null ? null : catalog.Secrets.Redact(message.Finish));
        writer.DescendantProjectionChanged(run);
        return Result<bool>.Success(settled);
    }
}
