namespace Orux.Application.Persistence;

/// <summary>Reads usage projections.</summary>
public interface IUsageReader
{
    /// <summary>Checks whether the decision can be recovered.</summary>
    List<string?> CanRecoverDecision(string runId);
    /// <summary>Returns charges for attempts.</summary>
    List<ChargesProjection> Charges(string? cursor);
    /// <summary>Checks reservation.</summary>
    List<CheckReservationProjection> CheckReservation(
        string root,
        bool reuseSettledReservations);
    /// <summary>Checks unsettled attempts.</summary>
    List<CheckUnsettledAttemptsProjection> CheckUnsettledAttempts(string run);
    /// <summary>Returns cumulative progress for attempts.</summary>
    List<CumulativeProgressProjection> CumulativeProgress(
        bool discovery,
        string item);
    /// <summary>Returns execution pressure for attempts.</summary>
    List<ExecutionPressureProjection> ExecutionPressure(string run);
    /// <summary>Returns model invocations for attempts.</summary>
    List<ModelInvocationsProjection> ModelInvocations(
        string run,
        long cursor,
        int pageLimit);
    /// <summary>Has unsettled attempts.</summary>
    bool HasUnsettledAttempts(string root);
    /// <summary>Reads attempts data for execution pressure.</summary>
    string? ReadExecutionPressure(string run);
    /// <summary>Has model evidence.</summary>
    bool HasModelEvidence(string run, string attempt);
    /// <summary>Is operation uncertain.</summary>
    bool IsOperationUncertain(string run, string visit);
    /// <summary>Reads attempts data for recent discovery requests.</summary>
    long ReadRecentDiscoveryRequests(string started);
    /// <summary>Find cursor.</summary>
    long? FindCursor(string run, string after);
    /// <summary>Reads attempts data for record proposals.</summary>
    string? ReadRecordProposals(string attempt);
    /// <summary>Returns usage for run for attempts.</summary>
    Usage UsageForRun(string run, bool inclusive);
    /// <summary>Checks for matching root records in operating admissions.</summary>
    bool HasRoot(string root);
    /// <summary>Is admitted.</summary>
    bool IsAdmitted(string stimulus);
    /// <summary>Reads operating holds data for claim.</summary>
    bool HasOperatingHolds();
    /// <summary>Reads operating holds data for held work.</summary>
    long ReadHeldWork();
    /// <summary>Reads weekly charges data for authorize.</summary>
    bool HasPriceConflict(
        string? provider,
        string? model,
        string priceVersion,
        long ri,
        long ro);
    /// <summary>Reads weekly charges data for balance.</summary>
    Balance ReadBalance(long period);
    /// <summary>Reads weekly charges data for budget.</summary>
    long ReadBudget(long period, string started);
    /// <summary>Latest period.</summary>
    long? LatestPeriod();
    /// <summary>Returns model evidence for model evidence.</summary>
    List<ModelEvidenceProjection> ModelEvidence(
        string attempt,
        string direction);
    /// <summary>Returns direct usage for recall receipts.</summary>
    List<DirectUsageProjection> DirectUsage(string run);
    /// <summary>Reads recall receipts data for trace recall.</summary>
    bool HasRecallReceipts(string root);
}

/// <summary>Persists usage changes in the command transaction.</summary>
public interface IUsageStore : IUsageReader
{
    /// <summary>Inserts attempts data for reserve attempt.</summary>
    void ReserveAttempt(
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
    /// <summary>Records prompt change.</summary>
    void RecordPromptChange(
        string attempt,
        string previous,
        string section,
        long bytes);
    /// <summary>Records window.</summary>
    void RecordWindow(string attempt, string? report);
    /// <summary>Records proposals.</summary>
    void RecordProposals(string attempt, string tools, int callsLength);
    /// <summary>Await allowance.</summary>
    void AwaitAllowance(string run, string eventArg, long reset);
    /// <summary>Admit operating.</summary>
    void AdmitOperating(string root, string stimulus, long period);
    /// <summary>Check lease.</summary>
    void CheckLease(string run, int runAgeSeconds);
    /// <summary>Inserts operating periods data for reserve attempt.</summary>
    void RecordOperatingPeriod(long period, long? tokens, long? gbpNano);
    /// <summary>Hold objective.</summary>
    void HoldObjective(string root);
    /// <summary>Hold execution.</summary>
    void HoldExecution(string root);
    /// <summary>Release execution.</summary>
    void ReleaseExecution(string runId, string released);
    /// <summary>Inserts weekly charges data for reserve attempt.</summary>
    void ReserveWeeklyCharge(
        string attempt,
        long period,
        string? price,
        long ri,
        long ro);
    /// <summary>Verify usage.</summary>
    bool VerifyUsage(string attempt, long input, long output);
    /// <summary>Capture model evidence.</summary>
    void CaptureModelEvidence(
        string attempt,
        string direction,
        string availability,
        string? body);
    /// <summary>Expire evidence.</summary>
    void ExpireEvidence(string run);
    /// <summary>Record recall.</summary>
    void RecordRecall(
        string root,
        string? run,
        string? visit,
        string digest,
        string sources);
    /// <summary>Inserts recall deliveries data for trace recall.</summary>
    void RecordDelivery(
        string attempt,
        string root,
        string digest,
        string origin);
    /// <summary>Inserts recall ambiguities data for trace recall.</summary>
    void RecordAmbiguity(string attempt, string root, string digest);

    /// <summary>Loads a reservation for one execution.</summary>
    UsageAttempt? Load(string run, string attempt);

    /// <summary>Compares all billable fields for a repeated settlement.</summary>
    bool Matches(UsageAttempt attempt, UsageReport report);

    /// <summary>Records provider evidence and the settlement outcome together.</summary>
    bool Save(
        UsageAttempt attempt,
        UsageReport report,
        bool estimatedInput,
        double? elapsed,
        string? finish);
}
