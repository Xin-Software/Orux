namespace Orux.Application.Ledger;

internal sealed class ExecutionStore(LedgerSession db)
{
    internal RunsMap Runs => db.Storage.Execution.Runs;
    internal MutationReceiptsMap MutationReceipts => db.Storage.Execution.MutationReceipts;
    internal ResolutionsMap Resolutions => db.Storage.Execution.Resolutions;
    internal InboxMap Inbox => db.Storage.Execution.Inbox;
    internal AnnotationsMap Annotations => db.Storage.Execution.Annotations;
    internal MetricsMap Metrics => db.Storage.Execution.Metrics;
    internal InvocationsMap Invocations => db.Storage.Execution.Invocations;
    internal WorkflowSubscriptionsMap WorkflowSubscriptions =>
        db.Storage.Execution.WorkflowSubscriptions;
    internal BlockQuestionsMap BlockQuestions => db.Storage.Execution.BlockQuestions;
    internal ActivityOccurrencesMap ActivityOccurrences => db.Storage.Execution.ActivityOccurrences;
    internal OccurrenceEvidenceMap OccurrenceEvidence => db.Storage.Execution.OccurrenceEvidence;
    internal BlockValuesMap BlockValues => db.Storage.Execution.BlockValues;
    internal EvidencePayloadsMap EvidencePayloads => db.Storage.Execution.EvidencePayloads;
    internal ExecutionCatalogMap ExecutionCatalog => db.Storage.Execution.ExecutionCatalog;
    internal DispatchingMap Dispatching => db.Storage.Execution.Dispatching;
    // A timeout preserves an earlier refusal. Invalid call output overrides it.
    internal void RecordTimeout(string run) => Runs.TrySetReason(run, "workflow_timeout");

    internal void RecordInvalidOutput(string run) => Runs.ReplaceReason(run, "call_output_invalid");
}
