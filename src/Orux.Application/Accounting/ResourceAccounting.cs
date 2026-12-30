using Orux.Core;

namespace Orux.Application.Accounting;

// The embedded accounting contract dispatches through the same pipeline as hosted requests.
internal sealed class ResourceAccounting(
    ICommandBus commands,
    IQueryBus queries,
    ExecutionLimits limits) : IResourceAccounting
{
    public ExecutionLimits Limits { get; } = limits;

    public void SetReason(string run, string reason) =>
        _ = commands.Send<SetReasonCommand, int>(
            new SetReasonCommand(run, reason)).Require();

    public void RecordRefusal(
        string run,
        string reason,
        int limit,
        int requested,
        string unit) => _ = commands.Send<RecordRefusalCommand, int>(
            new RecordRefusalCommand(run, reason, limit, requested, unit, 0)).Require();

    public void RecordCompaction(
        string run,
        int omittedMessages,
        int beforeBytes,
        int afterBytes) => _ = commands.Send<RecordCompactionCommand, int>(
            new RecordCompactionCommand(run, omittedMessages, beforeBytes, afterBytes)).Require();

    public void RecordModelResponse(
        string run,
        string attempt,
        IReadOnlyList<PromptPart> response) =>
            _ = commands.Send<RecordModelResponseCommand, int>(
            new RecordModelResponseCommand(run, attempt, response)).Require();

    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        queries.Get<GetUsageQuery, Usage>(
            new GetUsageQuery(owner, run, inclusive)).Require();

    public string Reserve(
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null) =>
             commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(
                     run,
                     inputCap,
                     new(outputCap, "fixed"),
                     prompt,
                     false)).Require().Attempt;

    public ModelReservation ReserveModel(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null) =>
             commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(run, inputCap, output, prompt, true)).Require();

    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) => SettleReported(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput,
            null);

    public bool SettleReported(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        double? elapsedMs,
        string? finish,
        bool estimatedInput,
        CacheWrites? writes) =>
        commands.Send<SettleReportedCommand, bool>(
            new SettleReportedCommand(
                run,
                attempt,
                input,
                output,
                cached,
                reasoning,
                elapsedMs,
                finish,
                estimatedInput,
                writes)).Require();
}
