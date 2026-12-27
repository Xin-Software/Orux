namespace Orux.Core.Storage;

/// <summary>Defines storage operations for attempts.</summary>
public abstract class AttemptsMap
{
    /// <summary>Projects execution pressure data from attempts.</summary>
    public sealed class ExecutionPressureRow
    {
        /// <summary>Gets the block.</summary>
        public string? Block { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the tools.</summary>
        public string Tools { get; init; } = null!;
        /// <summary>Gets the count.</summary>
        public int Count { get; init; }
    }

    /// <summary>Projects model invocations data from attempts.</summary>
    public sealed class ModelInvocationsRow
    {
        /// <summary>Gets the visit.</summary>
        public string? Visit { get; init; }
        /// <summary>Gets the block.</summary>
        public string? Block { get; init; }
        /// <summary>Gets the settled.</summary>
        public string? Settled { get; init; }
        /// <summary>Gets the provider.</summary>
        public string? Provider { get; init; }
        /// <summary>Gets the model.</summary>
        public string? Model { get; init; }
        /// <summary>Gets the input.</summary>
        public long? Input { get; init; }
        /// <summary>Gets the output.</summary>
        public long? Output { get; init; }
        /// <summary>Gets the cached.</summary>
        public long? Cached { get; init; }
        /// <summary>Gets the reasoning.</summary>
        public long? Reasoning { get; init; }
        /// <summary>Gets the finish.</summary>
        public string? Finish { get; init; }
        /// <summary>Gets the availability.</summary>
        public string? Availability { get; init; }
        /// <summary>Gets the output availability.</summary>
        public string? OutputAvailability { get; init; }
        /// <summary>Gets the source.</summary>
        public string? Source { get; init; }
        /// <summary>Gets the price.</summary>
        public string? Price { get; init; }
        /// <summary>Gets the brief.</summary>
        public long? Brief { get; init; }
        /// <summary>Gets the extended.</summary>
        public long? Extended { get; init; }
        /// <summary>Gets the duration.</summary>
        public double? Duration { get; init; }
        /// <summary>Gets the previous.</summary>
        public string? Previous { get; init; }
        /// <summary>Gets the report.</summary>
        public string? Report { get; init; }
        /// <summary>Gets the total.</summary>
        public long? Total { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the started.</summary>
        public string Started { get; init; } = null!;
        /// <summary>Gets the input cap.</summary>
        public long InputCap { get; init; }
        /// <summary>Gets the output cap.</summary>
        public long OutputCap { get; init; }
        /// <summary>Gets the section.</summary>
        public string Section { get; init; } = null!;
        /// <summary>Gets the bytes.</summary>
        public long Bytes { get; init; }
    }

    /// <summary>Projects charges data from attempts.</summary>
    public sealed class ChargesRow
    {
        /// <summary>Gets the stimulus.</summary>
        public string? Stimulus { get; init; }
        /// <summary>Gets the tokens.</summary>
        public long? Tokens { get; init; }
        /// <summary>Gets the gbp nano.</summary>
        public long? GbpNano { get; init; }
        /// <summary>Gets the provider.</summary>
        public string? Provider { get; init; }
        /// <summary>Gets the model.</summary>
        public string? Model { get; init; }
        /// <summary>Gets the price.</summary>
        public string? Price { get; init; }
        /// <summary>Gets the input.</summary>
        public long? Input { get; init; }
        /// <summary>Gets the output.</summary>
        public long? Output { get; init; }
        /// <summary>Gets the verified input.</summary>
        public long? VerifiedInput { get; init; }
        /// <summary>Gets the verified output.</summary>
        public long? VerifiedOutput { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the period.</summary>
        public long Period { get; init; }
        /// <summary>Gets the ri.</summary>
        public long Ri { get; init; }
        /// <summary>Gets the ro.</summary>
        public long Ro { get; init; }
        /// <summary>Gets the input cap.</summary>
        public long InputCap { get; init; }
        /// <summary>Gets the output cap.</summary>
        public long OutputCap { get; init; }
        /// <summary>Gets the billing state.</summary>
        public string BillingState { get; init; } = null!;
    }

    /// <summary>Projects cumulative progress data from attempts.</summary>
    public sealed class CumulativeProgressRow
    {
        /// <summary>Gets the activations.</summary>
        public long Activations { get; init; }
        /// <summary>Gets the requests.</summary>
        public long Requests { get; init; }
        /// <summary>Gets the input tokens.</summary>
        public long InputTokens { get; init; }
        /// <summary>Gets the output tokens.</summary>
        public long OutputTokens { get; init; }
        /// <summary>Gets the unsettled.</summary>
        public long Unsettled { get; init; }
        /// <summary>Gets the commands.</summary>
        public long Commands { get; init; }
        /// <summary>Gets the nonzero exits.</summary>
        public long NonzeroExits { get; init; }
    }

    /// <summary>Projects check unsettled attempts data from attempts.</summary>
    public sealed class CheckUnsettledAttemptsRow
    {
        /// <summary>Gets the visit.</summary>
        public string? Visit { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
    }

    /// <summary>Projects check reservation data from attempts.</summary>
    public sealed class CheckReservationRow
    {
        /// <summary>Gets the used.</summary>
        public long Used { get; init; }
        /// <summary>Gets the reserved.</summary>
        public long Reserved { get; init; }
    }

    /// <summary>Projects usage for run data from attempts.</summary>
    public sealed class UsageForRunRow
    {
        /// <summary>Gets the calls.</summary>
        public long Calls { get; init; }
        /// <summary>Gets the reserved input.</summary>
        public long ReservedInput { get; init; }
        /// <summary>Gets the reserved output.</summary>
        public long ReservedOutput { get; init; }
        /// <summary>Gets the reported input.</summary>
        public long ReportedInput { get; init; }
        /// <summary>Gets the reported output.</summary>
        public long ReportedOutput { get; init; }
        /// <summary>Gets the unsettled.</summary>
        public long Unsettled { get; init; }
        /// <summary>Gets the reported cached input.</summary>
        public long ReportedCachedInput { get; init; }
        /// <summary>Gets the reported reasoning.</summary>
        public long ReportedReasoning { get; init; }
    }

    /// <summary>Checks whether the decision can be recovered.</summary>
    public abstract List<string?> CanRecoverDecision(string runId);
    /// <summary>Returns charges for attempts.</summary>
    public abstract List<ChargesRow> Charges(string? cursor);
    /// <summary>Checks reservation.</summary>
    public abstract List<CheckReservationRow> CheckReservation(
        string root,
        bool reuseSettledReservations);
    /// <summary>Checks unsettled attempts.</summary>
    public abstract List<CheckUnsettledAttemptsRow> CheckUnsettledAttempts(string run);
    /// <summary>Returns cumulative progress for attempts.</summary>
    public abstract List<CumulativeProgressRow> CumulativeProgress(
        bool discovery,
        string item);
    /// <summary>Returns execution pressure for attempts.</summary>
    public abstract List<ExecutionPressureRow> ExecutionPressure(string run);
    /// <summary>Returns model invocations for attempts.</summary>
    public abstract List<ModelInvocationsRow> ModelInvocations(
        string run,
        long cursor,
        int pageLimit);
    /// <summary>Reads attempts data for check unsettled attempts.</summary>
    public abstract long? ReadCheckUnsettledAttempts(string root);
    /// <summary>Reads attempts data for execution pressure.</summary>
    public abstract object? ReadExecutionPressure(string run);
    /// <summary>Reads attempts data for model evidence.</summary>
    public abstract long? ReadModelEvidence(string run, string attempt);
    /// <summary>Reads attempts data for operation uncertain.</summary>
    public abstract long? ReadOperationUncertain(string run, string visit);
    /// <summary>Reads attempts data for recent discovery requests.</summary>
    public abstract object? ReadRecentDiscoveryRequests(string started);
    /// <summary>Reads attempts data for record cursor.</summary>
    public abstract object? ReadRecordCursor(string run, string after);
    /// <summary>Reads attempts data for record proposals.</summary>
    public abstract object? ReadRecordProposals(string attempt);
    /// <summary>Reads attempts data for settle reported.</summary>
    public abstract long? ReadSettleReported(
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended);
    /// <summary>Reads attempts data for settle reported state.</summary>
    public abstract object? ReadSettleReportedState(string run, string attempt);
    /// <summary>Returns usage for run for attempts.</summary>
    public abstract List<UsageForRunRow> UsageForRun(string run, bool inclusive);
    /// <summary>Inserts attempts data for reserve attempt.</summary>
    public abstract int InsertReserveAttempt(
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
    /// <summary>Updates attempts data for settle reported.</summary>
    public abstract int UpdateSettleReported(
        string run,
        string attempt,
        string? settled,
        double? elapsedMs,
        string? finish);
    /// <summary>Updates attempts data for settle reported input.</summary>
    public abstract int UpdateSettleReportedInput(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        bool allowOverflow);
    /// <summary>Updates attempts data for settle reported state.</summary>
    public abstract int UpdateSettleReportedState(
        string run,
        string attempt,
        long? input,
        long? output);
    /// <summary>Records prompt change.</summary>
    public abstract int RecordPromptChange(
        string attempt,
        string previous,
        string section,
        long bytes);
    /// <summary>Records window.</summary>
    public abstract int RecordWindow(string attempt, string? report);
    /// <summary>Records proposals.</summary>
    public abstract int RecordProposals(string attempt, string tools, int callsLength);
    /// <summary>Returns report for attempts.</summary>
    public abstract int Report(
        string attempt,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended);
}
