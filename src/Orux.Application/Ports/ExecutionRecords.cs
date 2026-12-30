namespace Orux.Application.Ports;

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
        string? status = null);

    /// <summary>Returns observed evidence for an activity port value.</summary>
    ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port);

    /// <summary>Lists the model invocations observed in an execution.</summary>
    RecordPage<ModelInvocationRecord> ModelInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50);

    /// <summary>Returns request or response evidence for a model invocation.</summary>
    ModelValueEvidence ModelEvidence(string owner, string run, string attempt, string direction);

    /// <summary>Lists the tool invocations observed in an execution.</summary>
    RecordPage<ToolInvocationRecord> ToolInvocations(
        string owner,
        string run,
        string? after = null,
        int limit = 50);

    /// <summary>Lists executions invoked by a parent execution.</summary>
    RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50);

    /// <summary>Returns result evidence for a tool invocation.</summary>
    ToolValueEvidence ToolEvidence(string owner, string run, string invocation);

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
        bool authored = true,
        string? title = null);

    /// <summary>Lists activity occurrences observed in an execution.</summary>
    RecordPage<ActivityOccurrence> Occurrences(
        string owner,
        string run,
        string? after = null,
        int limit = 50);

    /// <summary>Returns a single observed activity occurrence.</summary>
    ActivityOccurrence Occurrence(string owner, string run, string id);
}
