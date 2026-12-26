namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionStore(SqliteWriteContext db)
{
    internal RunsMap Runs { get; } = new(db);
    internal MutationReceiptsMap MutationReceipts { get; } = new(db);
    internal ResolutionsMap Resolutions { get; } = new(db);
    internal InboxMap Inbox { get; } = new(db);
    internal AnnotationsMap Annotations { get; } = new(db);
    internal MetricsMap Metrics { get; } = new(db);
    internal InvocationsMap Invocations { get; } = new(db);
    internal WorkflowSubscriptionsMap WorkflowSubscriptions { get; } = new(db);
    internal BlockQuestionsMap BlockQuestions { get; } = new(db);
    internal ActivityOccurrencesMap ActivityOccurrences { get; } = new(db);
    internal OccurrenceEvidenceMap OccurrenceEvidence { get; } = new(db);
    internal BlockValuesMap BlockValues { get; } = new(db);
    internal EvidencePayloadsMap EvidencePayloads { get; } = new(db);
    internal ExecutionCatalogMap ExecutionCatalog { get; } = new(db);
    internal DispatchingMap Dispatching { get; } = new(db);
    // A timeout preserves an earlier refusal. Invalid call output overrides it.
    internal void RecordTimeout(string run) => Runs.TrySetReason(run, "workflow_timeout");

    internal void RecordInvalidOutput(string run) => Runs.ReplaceReason(run, "call_output_invalid");
}
