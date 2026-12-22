using System.Text.Json;

namespace Orux.Core;

// These are observations and operational records, never scheduling or resumability inputs.
/// <summary>Captures an observed activation of a workflow activity.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="ExecutionId">The execution identifier.</param>
/// <param name="ActivityId">The activity identifier.</param>
/// <param name="Title">The activity title.</param>
/// <param name="Number">The activation number.</param>
/// <param name="Status">The observed status.</param>
/// <param name="ResultCase">The result case, if recorded.</param>
/// <param name="Behavior">The recorded behavior, if available.</param>
/// <param name="Outcomes">The observed outcome names.</param>
/// <param name="StartedAt">When the work started.</param>
/// <param name="UpdatedAt">When the record was updated.</param>
/// <param name="CompletedAt">When the occurrence completed.</param>
/// <param name="ObservedDurationMs">The observed duration in milliseconds.</param>
/// <param name="Activations">The number of activations.</param>
/// <param name="Provenance">The provenance observations.</param>
/// <param name="Phases">The observed background phases.</param>
/// <param name="ModelBinding">The effective model binding.</param>
public sealed record ActivityOccurrence(
    string Id,
    string ExecutionId,
    string ActivityId,
    string? Title,
    int Number,
    string Status,
    string? ResultCase,
    string? Behavior,
    string[] Outcomes,
    string StartedAt,
    string UpdatedAt,
    string? CompletedAt,
    double ObservedDurationMs,
    int Activations,
    OccurrenceProvenance? Provenance,
    BackgroundPhases Phases,
    EffectiveModelBinding? ModelBinding
);

/// <summary>Identifies the kind of an unsuccessful workflow result.</summary>
public enum UnsuccessfulCase
{
    /// <summary>The workflow operation failed.</summary>
    Failure,

    /// <summary>The workflow operation was cancelled.</summary>
    Cancelled
}

/// <summary>Identifies an execution visit related to an observation.</summary>
/// <param name="RunId">The execution identifier.</param>
/// <param name="VisitId">The visit identifier.</param>
public sealed record EvidenceReference(string RunId, string VisitId);

/// <summary>Describes the source of an operational outcome.</summary>
/// <param name="Code">The operational code.</param>
/// <param name="Message">The operational message.</param>
/// <param name="SourceId">The source identifier, if recorded.</param>
/// <param name="Evidence">The related evidence, if recorded.</param>
public sealed record OperationalOrigin(
    string? Code,
    string? Message,
    string? SourceId,
    EvidenceReference? Evidence
);

/// <summary>Records the origin of an observed outcome.</summary>
/// <param name="Value">The recorded value, if available.</param>
public sealed record OriginObservation(OperationalOrigin Value);

/// <summary>Records an unsuccessful input to an activity.</summary>
/// <param name="Input">The input port identifier.</param>
/// <param name="Case">The unsuccessful case.</param>
/// <param name="Evidence">The related evidence, if recorded.</param>
public sealed record UnsuccessfulContribution(
    string Input,
    string Case,
    EvidenceReference? Evidence
);

/// <summary>Collects the unsuccessful inputs that contributed to an outcome.</summary>
/// <param name="Inputs">The unsuccessful inputs.</param>
public sealed record InputContributions(UnsuccessfulContribution[] Inputs);

/// <summary>Records evidence associated with an observed recovery.</summary>
/// <param name="Evidence">The related evidence, if recorded.</param>
public sealed record RecoveryObservation(EvidenceReference? Evidence);

/// <summary>Identifies the winning visit and source port in a race.</summary>
/// <param name="Visit">The winning visit identifier.</param>
/// <param name="Source">The source identifier.</param>
/// <param name="Port">The source port.</param>
public sealed record RaceWinner(string Visit, string Source, string Port);

/// <summary>Records the source and optional race winner of a cancellation.</summary>
/// <param name="Source">The source identifier.</param>
/// <param name="Winner">The winning visit, when applicable.</param>
public sealed record CancellationObservation(string Source, RaceWinner? Winner = null);

/// <summary>Records the size and message count effects of context compaction.</summary>
/// <param name="OmittedMessages">The number of messages omitted.</param>
/// <param name="BeforeBytes">The context size in bytes before compaction.</param>
/// <param name="AfterBytes">The context size in bytes after compaction.</param>
public sealed record CompactionObservation(int OmittedMessages, int BeforeBytes, int AfterBytes);

/// <summary>Describes an observed continuation destination.</summary>
/// <param name="Inferred">Whether the continuation was inferred.</param>
/// <param name="Destination">The continuation destination.</param>
public sealed record ContinuationObservation(bool Inferred, string Destination);

/// <summary>Collects the operational observations associated with an activity occurrence.</summary>
/// <param name="Origin">The observed origin.</param>
/// <param name="Contributions">The observed input contributions.</param>
/// <param name="Recovery">The observed recovery.</param>
/// <param name="CancellationRequest">The observed cancellation request.</param>
/// <param name="CancellationSettlement">The observed cancellation settlement.</param>
/// <param name="Compaction">The observed compaction.</param>
/// <param name="Continuation">The observed continuation.</param>
public sealed record OccurrenceProvenance(
    OriginObservation? Origin,
    InputContributions? Contributions,
    RecoveryObservation? Recovery,
    CancellationObservation? CancellationRequest,
    CancellationObservation? CancellationSettlement,
    CompactionObservation? Compaction,
    ContinuationObservation? Continuation = null
);

/// <summary>Records the status and duration of an observed phase.</summary>
/// <param name="Status">The observed status.</param>
/// <param name="ObservedAt">When the phase was observed.</param>
/// <param name="DurationMs">The duration in milliseconds, if available.</param>
public sealed record PhaseObservation(string Status, string ObservedAt, double? DurationMs);

/// <summary>Captures the effective model configuration for an occurrence.</summary>
/// <param name="Provider">The inference provider.</param>
/// <param name="Model">The provider model name.</param>
/// <param name="Revision">The record or binding revision.</param>
/// <param name="MaxOutputTokens">The maximum output tokens.</param>
/// <param name="ContextBytes">The configured context size in bytes.</param>
/// <param name="Reasoning">The effective reasoning setting.</param>
/// <param name="Temperature">The effective temperature.</param>
/// <param name="ProviderOptions">The effective provider options.</param>
public sealed record EffectiveModelBinding(
    string Provider,
    string? Model,
    string Revision,
    int? MaxOutputTokens,
    int ContextBytes,
    string? Reasoning,
    double? Temperature,
    JsonElement? ProviderOptions
);

/// <summary>Collects observations of the dispatch, background, and delivery phases.</summary>
/// <param name="Dispatch">The dispatch observation.</param>
/// <param name="Background">The background phase observation.</param>
/// <param name="Delivery">The delivery observation.</param>
public sealed record BackgroundPhases(
    PhaseObservation? Dispatch,
    PhaseObservation? Background,
    PhaseObservation? Delivery
);

/// <summary>Represents a page of records and its continuation cursor.</summary>
/// <typeparam name="T">The type of record in the page.</typeparam>
/// <param name="Items">The records on the page.</param>
/// <param name="NextCursor">The cursor for the next page, if available.</param>
public sealed record RecordPage<T>(IReadOnlyList<T> Items, string? NextCursor);

/// <summary>Describes evidence available for an activity port value.</summary>
/// <param name="OccurrenceId">The activity occurrence identifier.</param>
/// <param name="PortId">The port identifier.</param>
/// <param name="Direction">The direction of the value.</param>
/// <param name="Availability">The availability of the evidence.</param>
/// <param name="Value">The recorded value, if available.</param>
/// <param name="ResultCase">The result case, if recorded.</param>
/// <param name="Contract">The associated value contract, if available.</param>
public sealed record ValueEvidence(
    string OccurrenceId,
    string PortId,
    string Direction,
    string Availability,
    JsonElement? Value,
    string? ResultCase = null,
    JsonElement? Contract = null
);

/// <summary>Reads execution records and records lifecycle observations.</summary>
public interface IExecutionRecords
{
    /// <summary>Returns the current record revision and status for an execution.</summary>
    ExecutionRecordChange RecordChange(string owner, string run);

    /// <summary>Returns an execution record by identifier.</summary>
    ExecutionRecord Execution(string owner, string id);

    /// <summary>Lists execution records using cursor pagination and optional filters.</summary>
    RecordPage<ExecutionRecord> Executions(
        string owner,
        string? after = null,
        int limit = 50,
        string? workflow = null,
        string? status = null
    );

    /// <summary>Returns observed evidence for an activity port value.</summary>
    ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port
    );

    /// <summary>Lists the model invocations observed in an execution.</summary>
    RecordPage<ModelInvocationRecord> ModelInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50
    );

    /// <summary>Returns request or response evidence for a model invocation.</summary>
    ModelValueEvidence ModelEvidence(string owner, string run, string attempt, string direction);

    /// <summary>Lists the tool invocations observed in an execution.</summary>
    RecordPage<ToolInvocationRecord> ToolInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50
    );

    /// <summary>Lists executions invoked by a parent execution.</summary>
    RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50
    );

    /// <summary>Returns result evidence for a tool invocation.</summary>
    ToolValueEvidence ToolEvidence(string owner, string run, string invocation);

    /// <summary>Records that a native checkpoint was observed.</summary>
    void CheckpointObserved(string run);

    /// <summary>Records an activity lifecycle observation.</summary>
    void RecordActivity(
        string run,
        string activity,
        string occurrence,
        string type,
        double? durationMs = null,
        string? ownerOccurrence = null,
        string? ownerActivity = null,
        string? phase = null,
        bool authored = true
    );

    /// <summary>Lists activity occurrences observed in an execution.</summary>
    RecordPage<ActivityOccurrence> Occurrences(
        string owner,
        string run,
        string? after = null,
        int limit = 50
    );

    /// <summary>Returns a single observed activity occurrence.</summary>
    ActivityOccurrence Occurrence(string owner, string run, string id);
}

/// <summary>Records an observed model invocation and its usage.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="ExecutionId">The execution identifier.</param>
/// <param name="OccurrenceId">The activity occurrence identifier.</param>
/// <param name="ActivityId">The activity identifier.</param>
/// <param name="Status">The observed status.</param>
/// <param name="StartedAt">When the work started.</param>
/// <param name="SettledAt">When the invocation settled.</param>
/// <param name="Provider">The inference provider.</param>
/// <param name="Model">The provider model name.</param>
/// <param name="ReservedInput">The reserved input tokens.</param>
/// <param name="ReservedOutput">The reserved output tokens.</param>
/// <param name="InputTokens">The observed input tokens.</param>
/// <param name="OutputTokens">The observed output tokens.</param>
/// <param name="CachedTokens">The observed cached tokens.</param>
/// <param name="ReasoningTokens">The observed reasoning tokens.</param>
/// <param name="DurationMs">The duration in milliseconds, if available.</param>
/// <param name="FinishReason">The provider finish reason.</param>
/// <param name="RequestEvidence">The availability of the request evidence.</param>
/// <param name="ResponseEvidence">The availability of the response evidence.</param>
public sealed record ModelInvocationRecord(
    string Id,
    string ExecutionId,
    string? OccurrenceId,
    string? ActivityId,
    string Status,
    string StartedAt,
    string? SettledAt,
    string? Provider,
    string? Model,
    long ReservedInput,
    long ReservedOutput,
    long? InputTokens,
    long? OutputTokens,
    long? CachedTokens,
    long? ReasoningTokens,
    double? DurationMs,
    string? FinishReason,
    string RequestEvidence,
    string ResponseEvidence
)
{
    /// <summary>Gets the constraint that selected the output allowance.</summary>
    public string? OutputLimitSource { get; init; }

    /// <summary>Gets the context selection estimates for this request.</summary>
    public SectionReport? Sections { get; init; }

    /// <summary>Gets the price version from the optional weekly policy.</summary>
    public string? PriceVersion { get; init; }

    /// <summary>Gets the comparison with a preceding attempt in the same run.</summary>
    public PromptComparison? PrefixComparison { get; init; }

    /// <summary>Gets reported cache writes where available.</summary>
    public CacheWrites? CacheWrites { get; init; }

    /// <summary>Gets ordinary input only when the provider distinguishes all categories.</summary>
    public long? OrdinaryInputTokens => InputTokens - CachedTokens - CacheWrites?.Total;
}

/// <summary>Compares ordered logical prompt parts before provider rendering.</summary>
/// <param name="Previous">The preceding attempt identifier.</param>
/// <param name="FirstChange">The first changed role or boundary.</param>
/// <param name="CommonBytes">The matching complete parts in UTF-8 JSON bytes.</param>
public sealed record PromptComparison(string Previous, string FirstChange, long CommonBytes);

/// <summary>Counts cache writes, including an optional lifetime breakdown.</summary>
/// <param name="Total">All written input tokens.</param>
/// <param name="Short">Tokens written for thirty minutes.</param>
/// <param name="Extended">Tokens written for twelve hours.</param>
public sealed record CacheWrites(long Total, long? Short, long? Extended);

/// <summary>Records an observed tool invocation and its settlement state.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="ExecutionId">The execution identifier.</param>
/// <param name="OccurrenceId">The activity occurrence identifier.</param>
/// <param name="Tool">The invoked tool name.</param>
/// <param name="Status">The observed status.</param>
/// <param name="StartedAt">When the work started.</param>
/// <param name="SettledAt">When the invocation settled.</param>
/// <param name="Dispatched">Whether the invocation was dispatched.</param>
/// <param name="Settled">Whether the invocation settled.</param>
/// <param name="Uncertain">Whether the outcome is uncertain.</param>
/// <param name="Approved">Whether the invocation was approved.</param>
/// <param name="ResultEvidence">The availability of the result evidence.</param>
/// <param name="Kind">The tool invocation kind.</param>
/// <param name="ChildExecutionId">The child execution identifier.</param>
/// <param name="ModelCallId">The model call identifier.</param>
/// <param name="ModelInvocationId">The associated model invocation identifier.</param>
public sealed record ToolInvocationRecord(
    string Id,
    string ExecutionId,
    string? OccurrenceId,
    string? Tool,
    string Status,
    string StartedAt,
    string? SettledAt,
    bool Dispatched,
    bool Settled,
    bool Uncertain,
    bool Approved,
    string ResultEvidence,
    string Kind = "registered",
    string? ChildExecutionId = null,
    string? ModelCallId = null,
    string? ModelInvocationId = null
)
{
    /// <summary>Gets the process outcome for this invocation.</summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    public ProcessReceipt? Process { get; init; }
}

/// <summary>Records the environment, access and outcome of a process.</summary>
public sealed record ProcessReceipt(
    string Environment,
    string? Workspace,
    string Access,
    int? ExitCode,
    string? Error
);

// Latest observed successful native commit only. It is NOT a watermark for the current
// record revision, observed occurrences, or settled/consumed operational receipts.
/// <summary>Summarizes a workflow execution and its observed outcome.</summary>
/// <param name="Id">The record identifier.</param>
/// <param name="WorkflowId">The workflow identifier.</param>
/// <param name="WorkflowRevision">The executed workflow revision.</param>
/// <param name="Status">The observed status.</param>
/// <param name="AdmittedAt">When the execution was admitted.</param>
/// <param name="UpdatedAt">When the record was updated.</param>
/// <param name="NativeCheckpointObservedAt">When a native checkpoint was last observed.</param>
/// <param name="ParentExecutionId">The parent execution identifier.</param>
/// <param name="ParentOccurrenceId">The parent occurrence identifier.</param>
/// <param name="ApplicationOutcome">The completed application outcome, if available.</param>
/// <param name="Value">The recorded value, if available.</param>
/// <param name="Reason">The operational reason.</param>
/// <param name="Usage">The observed execution usage.</param>
/// <param name="ResultCase">The result case, if recorded.</param>
/// <param name="Failure">The failure details, if any.</param>
/// <param name="Cancellation">The cancellation details, if any.</param>
public sealed record ExecutionRecord(
    string Id,
    string WorkflowId,
    string WorkflowRevision,
    string Status,
    string AdmittedAt,
    string UpdatedAt,
    string? NativeCheckpointObservedAt,
    string? ParentExecutionId,
    string? ParentOccurrenceId,
    string? ApplicationOutcome,
    JsonElement? Value,
    string? Reason,
    Usage Usage,
    string? ResultCase,
    JsonElement? Failure,
    JsonElement? Cancellation
);

/// <summary>Identifies a revision of an execution record.</summary>
/// <param name="ExecutionId">The execution identifier.</param>
/// <param name="Revision">The record or binding revision.</param>
/// <param name="Status">The observed status.</param>
public sealed record ExecutionRecordChange(string ExecutionId, long Revision, string Status);

/// <summary>Describes the request or response evidence for a model invocation.</summary>
/// <param name="InvocationId">The invocation identifier.</param>
/// <param name="Direction">The direction of the value.</param>
/// <param name="Availability">The availability of the evidence.</param>
/// <param name="Value">The recorded value, if available.</param>
public sealed record ModelValueEvidence(
    string InvocationId,
    string Direction,
    string Availability,
    JsonElement? Value
);

/// <summary>Describes result evidence for a tool invocation.</summary>
/// <param name="InvocationId">The invocation identifier.</param>
/// <param name="Availability">The availability of the evidence.</param>
/// <param name="Value">The recorded value, if available.</param>
public sealed record ToolValueEvidence(
    string InvocationId,
    string Availability,
    JsonElement? Value
);
