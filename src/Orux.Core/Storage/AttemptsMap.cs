namespace Orux.Core.Storage;

internal abstract class AttemptsMap
{
    internal sealed class ExecutionPressureRow
    {
        internal string? Block { get; init; }
        internal string Id { get; init; } = null!;
        internal string Tools { get; init; } = null!;
        internal int Count { get; init; }
    }

    internal sealed class ModelInvocationsRow
    {
        internal string? Visit { get; init; }
        internal string? Block { get; init; }
        internal string? Settled { get; init; }
        internal string? Provider { get; init; }
        internal string? Model { get; init; }
        internal long? Input { get; init; }
        internal long? Output { get; init; }
        internal long? Cached { get; init; }
        internal long? Reasoning { get; init; }
        internal string? Finish { get; init; }
        internal string? Availability { get; init; }
        internal string? OutputAvailability { get; init; }
        internal string? Source { get; init; }
        internal string? Price { get; init; }
        internal long? Brief { get; init; }
        internal long? Extended { get; init; }
        internal double? Duration { get; init; }
        internal string? Previous { get; init; }
        internal string? Report { get; init; }
        internal long? Total { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Started { get; init; } = null!;
        internal long InputCap { get; init; }
        internal long OutputCap { get; init; }
        internal string Section { get; init; } = null!;
        internal long Bytes { get; init; }
    }

    internal sealed class ChargesRow
    {
        internal string? Stimulus { get; init; }
        internal long? Tokens { get; init; }
        internal long? GbpNano { get; init; }
        internal string? Provider { get; init; }
        internal string? Model { get; init; }
        internal string? Price { get; init; }
        internal long? Input { get; init; }
        internal long? Output { get; init; }
        internal long? VerifiedInput { get; init; }
        internal long? VerifiedOutput { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal long Period { get; init; }
        internal long Ri { get; init; }
        internal long Ro { get; init; }
        internal long InputCap { get; init; }
        internal long OutputCap { get; init; }
        internal string BillingState { get; init; } = null!;
    }

    internal sealed class CumulativeProgressRow
    {
        internal long Activations { get; init; }
        internal long Requests { get; init; }
        internal long InputTokens { get; init; }
        internal long OutputTokens { get; init; }
        internal long Unsettled { get; init; }
        internal long Commands { get; init; }
        internal long NonzeroExits { get; init; }
    }

    internal sealed class CheckUnsettledAttemptsRow
    {
        internal string? Visit { get; init; }
        internal string State { get; init; } = null!;
    }

    internal sealed class CheckReservationRow
    {
        internal long Used { get; init; }
        internal long Reserved { get; init; }
    }

    internal sealed class UsageForRunRow
    {
        internal long Calls { get; init; }
        internal long ReservedInput { get; init; }
        internal long ReservedOutput { get; init; }
        internal long ReportedInput { get; init; }
        internal long ReportedOutput { get; init; }
        internal long Unsettled { get; init; }
        internal long ReportedCachedInput { get; init; }
        internal long ReportedReasoning { get; init; }
    }

    internal abstract List<string?> CanRecoverDecision(string runId);
    internal abstract List<ChargesRow> Charges(string? cursor);
    internal abstract List<CheckReservationRow> CheckReservation(
        string root,
        bool reuseSettledReservations);
    internal abstract List<CheckUnsettledAttemptsRow> CheckUnsettledAttempts(string run);
    internal abstract List<CumulativeProgressRow> CumulativeProgress(
        bool discovery,
        string item);
    internal abstract List<ExecutionPressureRow> ExecutionPressure(string run);
    internal abstract List<ModelInvocationsRow> ModelInvocations(
        string run,
        long cursor,
        int pageLimit);
    internal abstract long? ReadCheckUnsettledAttempts(string root);
    internal abstract object? ReadExecutionPressure(string run);
    internal abstract long? ReadModelEvidence(string run, string attempt);
    internal abstract long? ReadOperationUncertain(string run, string visit);
    internal abstract object? ReadRecentDiscoveryRequests(string started);
    internal abstract object? ReadRecordCursor(string run, string after);
    internal abstract object? ReadRecordProposals(string attempt);
    internal abstract long? ReadSettleReported(
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended);
    internal abstract object? ReadSettleReportedState(string run, string attempt);
    internal abstract List<UsageForRunRow> UsageForRun(string run, bool inclusive);
    internal abstract int InsertReserveAttempt(
        string id,
        string run,
        int inputCap,
        int outputCap,
        string? block,
        string? visit,
        string started,
        string? provider,
        string? model,
        string source);
    internal abstract int UpdateSettleReported(
        string run,
        string attempt,
        string? settled,
        double? elapsedMs,
        string? finish);
    internal abstract int UpdateSettleReportedInput(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        bool allowOverflow);
    internal abstract int UpdateSettleReportedState(
        string run,
        string attempt,
        long? input,
        long? output);
    internal abstract int RecordPromptChange(
        string attempt,
        string previous,
        string section,
        long bytes);
    internal abstract int RecordWindow(string attempt, string? report);
    internal abstract int RecordProposals(string attempt, string tools, int callsLength);
    internal abstract int Report(
        string attempt,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended);
}
