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
    /// <summary>Reads attempts data for check unsettled attempts.</summary>
    long? ReadCheckUnsettledAttempts(string root);
    /// <summary>Reads attempts data for execution pressure.</summary>
    object? ReadExecutionPressure(string run);
    /// <summary>Reads attempts data for model evidence.</summary>
    long? ReadModelEvidence(string run, string attempt);
    /// <summary>Reads attempts data for operation uncertain.</summary>
    long? ReadOperationUncertain(string run, string visit);
    /// <summary>Reads attempts data for recent discovery requests.</summary>
    object? ReadRecentDiscoveryRequests(string started);
    /// <summary>Reads attempts data for record cursor.</summary>
    object? ReadRecordCursor(string run, string after);
    /// <summary>Reads attempts data for record proposals.</summary>
    object? ReadRecordProposals(string attempt);
    /// <summary>Returns usage for run for attempts.</summary>
    Usage UsageForRun(string run, bool inclusive);
    /// <summary>Checks for matching root records in operating admissions.</summary>
    long? HasRoot(string root);
    /// <summary>Reads operating admissions data for admitted.</summary>
    long? ReadAdmitted(string stimulus);
    /// <summary>Reads operating holds data for claim.</summary>
    long? ReadClaim();
    /// <summary>Reads operating holds data for held work.</summary>
    object? ReadHeldWork();
    /// <summary>Reads weekly charges data for authorize.</summary>
    long? ReadAuthorize(
        string? provider,
        string? model,
        string priceVersion,
        long ri,
        long ro);
    /// <summary>Reads weekly charges data for balance.</summary>
    Balance ReadBalance(long period);
    /// <summary>Reads weekly charges data for budget.</summary>
    object? ReadBudget(long period, string started);
    /// <summary>Reads weekly charges data for period.</summary>
    object? ReadPeriod();
    /// <summary>Returns model evidence for model evidence.</summary>
    List<ModelEvidenceProjection> ModelEvidence(
        string attempt,
        string direction);
    /// <summary>Returns direct usage for recall receipts.</summary>
    List<DirectUsageProjection> DirectUsage(string run);
    /// <summary>Reads recall receipts data for trace recall.</summary>
    long? ReadTraceRecall(string root);
}

/// <summary>Persists usage changes in the command transaction.</summary>
public interface IUsageStore : IUsageReader
{
    /// <summary>Inserts attempts data for reserve attempt.</summary>
    int ReserveAttempt(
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
    int RecordPromptChange(
        string attempt,
        string previous,
        string section,
        long bytes);
    /// <summary>Records window.</summary>
    int RecordWindow(string attempt, string? report);
    /// <summary>Records proposals.</summary>
    int RecordProposals(string attempt, string tools, int callsLength);
    /// <summary>Inserts budget waits data for await allowance.</summary>
    int InsertAwaitAllowance(string run, string eventArg, long reset);
    /// <summary>Inserts operating admissions data for admit operating.</summary>
    int InsertAdmitOperating(string root, string stimulus, long period);
    /// <summary>Updates operating admissions data for check operating lease.</summary>
    int UpdateCheckOperatingLease(string run, int runAgeSeconds);
    /// <summary>Inserts operating periods data for reserve attempt.</summary>
    int RecordOperatingPeriod(long period, long? tokens, long? gbpNano);
    /// <summary>Inserts operating holds data for queue objective.</summary>
    int InsertQueueObjective(string root);
    /// <summary>Inserts operating holds data for release execution.</summary>
    int InsertReleaseExecution(string root);
    /// <summary>Updates operating holds data for release execution.</summary>
    int UpdateReleaseExecution(string runId, string released);
    /// <summary>Inserts weekly charges data for reserve attempt.</summary>
    int ReserveWeeklyCharge(
        string attempt,
        long period,
        string? price,
        long ri,
        long ro);
    /// <summary>Updates weekly charges data for verify usage.</summary>
    int UpdateVerifyUsage(string attempt, long input, long output);
    /// <summary>Inserts model evidence data for capture model evidence.</summary>
    int InsertCaptureModelEvidence(
        string attempt,
        string direction,
        string availability,
        string? body);
    /// <summary>Updates model evidence data for expire evidence.</summary>
    int UpdateExpireEvidence(string run);
    /// <summary>Inserts recall receipts data for record recall.</summary>
    int InsertRecordRecall(
        string root,
        string? run,
        string? visit,
        string digest,
        string sources);
    /// <summary>Inserts recall deliveries data for trace recall.</summary>
    int RecordDelivery(
        string attempt,
        string root,
        string digest,
        string origin);
    /// <summary>Inserts recall ambiguities data for trace recall.</summary>
    int RecordAmbiguity(string attempt, string root, string digest);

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
