namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionStore(SqliteWriteContext db)
{
    internal RunsMap Runs { get; } = new(db);
    internal ActivityChargesMap ActivityCharges { get; } = new(db);
    internal MutationReceiptsMap MutationReceipts { get; } = new(db);
    internal ResolutionsMap Resolutions { get; } = new(db);
    internal InboxMap Inbox { get; } = new(db);
    internal AnnotationsMap Annotations { get; } = new(db);
    internal PoliciesMap Policies { get; } = new(db);
    internal ReasonsMap Reasons { get; } = new(db);
    internal MetricsMap Metrics { get; } = new(db);
    internal InvocationsMap Invocations { get; } = new(db);
    internal WorkflowSubscriptionsMap WorkflowSubscriptions { get; } = new(db);
    internal BlockQuestionsMap BlockQuestions { get; } = new(db);
    internal ActivityOccurrencesMap ActivityOccurrences { get; } = new(db);
    internal OccurrenceEvidenceMap OccurrenceEvidence { get; } = new(db);
    internal BlockValuesMap BlockValues { get; } = new(db);
    internal EvidencePayloadsMap EvidencePayloads { get; } = new(db);
    internal QuietRunsMap QuietRuns { get; } = new(db);
    internal ExecutionCatalogMap ExecutionCatalog { get; } = new(db);
    internal DispatchingMap Dispatching { get; } = new(db);
}
