namespace Orux.Core.Storage;

internal abstract class BrainTables
{
    internal abstract BrainInstallMap BrainInstall { get; }
    internal abstract BrainConfigMap BrainConfig { get; }
    internal abstract BrainPermitsMap BrainPermits { get; }
    internal abstract BrainInboxMap BrainInbox { get; }
    internal abstract BrainOriginsMap BrainOrigins { get; }
}

internal abstract class CheckpointTables
{
    internal abstract ExecutionCheckpointsMap ExecutionCheckpoints { get; }
    internal abstract OperationReceiptsMap OperationReceipts { get; }
}

internal abstract class ContextTables
{
    internal abstract ContextsMap Contexts { get; }
    internal abstract RevisionsMap Revisions { get; }
    internal abstract ContextValuesMap ContextValues { get; }
    internal abstract ReconciledMap Reconciled { get; }
    internal abstract RetiredContextsMap RetiredContexts { get; }
}

internal abstract class ConversationTables
{
    internal abstract AttentionLimitsMap AttentionLimits { get; }
    internal abstract DialogueTurnsMap DialogueTurns { get; }
    internal abstract DialogueExclusionsMap DialogueExclusions { get; }
    internal abstract FocusRoutesMap FocusRoutes { get; }
    internal abstract FocusPinsMap FocusPins { get; }
    internal abstract FollowupSubjectsMap FollowupSubjects { get; }
    internal abstract WorkingMemoryMap WorkingMemory { get; }
    internal abstract FocusEpisodesMap FocusEpisodes { get; }
    internal abstract DialogueSearchMap DialogueSearch { get; }
    internal abstract WorkDraftsMap WorkDrafts { get; }
    internal abstract WorkCheckpointsMap WorkCheckpoints { get; }
    internal abstract BrainBeliefsMap BrainBeliefs { get; }
}

internal abstract class DiscoveryTables
{
    internal abstract OpportunityCuesMap OpportunityCues { get; }
    internal abstract DiscoveryConfigMap DiscoveryConfig { get; }
    internal abstract DiscoveryItemsMap DiscoveryItems { get; }
    internal abstract DiscoveryCuesMap DiscoveryCues { get; }
    internal abstract DiscoveryMembersMap DiscoveryMembers { get; }
    internal abstract DiscoveryPresentedMap DiscoveryPresented { get; }
    internal abstract DiscoverySignalsMap DiscoverySignals { get; }
}

internal abstract class DispatchTables
{
    internal abstract ExternalMap External { get; }
    internal abstract CallbacksMap Callbacks { get; }
    internal abstract LocalIntentsMap LocalIntents { get; }
    internal abstract ProviderSnapshotsMap ProviderSnapshots { get; }
    internal abstract SnapshotProvidersMap SnapshotProviders { get; }
    internal abstract LocalCallsMap LocalCalls { get; }
    internal abstract ExternalDecisionsMap ExternalDecisions { get; }
    internal abstract ResourceScopesMap ResourceScopes { get; }
    internal abstract ToolArtifactsMap ToolArtifacts { get; }
    internal abstract ToolApprovalsMap ToolApprovals { get; }
    internal abstract ProcessResultsMap ProcessResults { get; }
}

internal abstract class DocumentTables
{
    internal abstract DocumentTypesMap DocumentTypes { get; }
    internal abstract DocumentsMap Documents { get; }
    internal abstract DocumentVersionsMap DocumentVersions { get; }
    internal abstract LearnedDocumentsMap LearnedDocuments { get; }
    internal abstract LearningReceiptsMap LearningReceipts { get; }
    internal abstract LearningReadsMap LearningReads { get; }
    internal abstract LearnedTypesMap LearnedTypes { get; }
    internal abstract DocumentSearchMap DocumentSearch { get; }
    internal abstract DocumentExactMap DocumentExact { get; }
    internal abstract MemoryPresentationsMap MemoryPresentations { get; }
    internal abstract MemoryTermsMap MemoryTerms { get; }
    internal abstract MemoryChallengesMap MemoryChallenges { get; }
    internal abstract DocumentEmbeddingsMap DocumentEmbeddings { get; }
    internal abstract ApprovedReferencesMap ApprovedReferences { get; }
    internal abstract ReferenceReadsMap ReferenceReads { get; }
    internal abstract ReferenceCitationsMap ReferenceCitations { get; }
}

internal abstract class ExecutionTables
{
    internal abstract RunsMap Runs { get; }
    internal abstract MutationReceiptsMap MutationReceipts { get; }
    internal abstract ResolutionsMap Resolutions { get; }
    internal abstract InboxMap Inbox { get; }
    internal abstract AnnotationsMap Annotations { get; }
    internal abstract MetricsMap Metrics { get; }
    internal abstract InvocationsMap Invocations { get; }
    internal abstract WorkflowSubscriptionsMap WorkflowSubscriptions { get; }
    internal abstract BlockQuestionsMap BlockQuestions { get; }
    internal abstract ActivityOccurrencesMap ActivityOccurrences { get; }
    internal abstract OccurrenceEvidenceMap OccurrenceEvidence { get; }
    internal abstract BlockValuesMap BlockValues { get; }
    internal abstract EvidencePayloadsMap EvidencePayloads { get; }
    internal abstract ExecutionCatalogMap ExecutionCatalog { get; }
    internal abstract DispatchingMap Dispatching { get; }
}

internal abstract class GrantTables
{
    internal abstract BearerGrantsMap BearerGrants { get; }
    internal abstract CustomBrainGrantsMap CustomBrainGrants { get; }
    internal abstract CommandGrantsMap CommandGrants { get; }
    internal abstract GrantRunsMap GrantRuns { get; }
    internal abstract GrantAuditMap GrantAudit { get; }
}

internal abstract class MemoryTables
{
    internal abstract OperatorMemoriesMap OperatorMemories { get; }
    internal abstract MemoryRevisionsMap MemoryRevisions { get; }
    internal abstract MemorySearchMap MemorySearch { get; }
}

internal abstract class PromiseTables
{
    internal abstract BrainPromisesMap BrainPromises { get; }
    internal abstract ForecastLinksMap ForecastLinks { get; }
    internal abstract ForecastIntentionsMap ForecastIntentions { get; }
}

internal abstract class RelationshipTables
{
    internal abstract ExchangeLinksMap ExchangeLinks { get; }
    internal abstract RelationshipChangesMap RelationshipChanges { get; }
    internal abstract GraphCursorMap GraphCursor { get; }
    internal abstract RelationshipReviewsMap RelationshipReviews { get; }
    internal abstract DocumentEdgesMap DocumentEdges { get; }
}

internal abstract class SessionTables
{
    internal abstract SessionsMap Sessions { get; }
    internal abstract PreferencesMap Preferences { get; }
    internal abstract SessionProvidersMap SessionProviders { get; }
    internal abstract WorkspaceUsageMap WorkspaceUsage { get; }
    internal abstract ChildSessionsMap ChildSessions { get; }
    internal abstract CheckoutsMap Checkouts { get; }
    internal abstract CheckoutRequestsMap CheckoutRequests { get; }
}

internal abstract class TaskTables
{
    internal abstract TaskEventsMap TaskEvents { get; }
    internal abstract TaskUpdatesMap TaskUpdates { get; }
}

internal abstract class UsageTables
{
    internal abstract AttemptsMap Attempts { get; }
    internal abstract BudgetWaitsMap BudgetWaits { get; }
    internal abstract OperatingAdmissionsMap OperatingAdmissions { get; }
    internal abstract OperatingPeriodsMap OperatingPeriods { get; }
    internal abstract OperatingHoldsMap OperatingHolds { get; }
    internal abstract WeeklyChargesMap WeeklyCharges { get; }
    internal abstract ModelEvidenceMap ModelEvidence { get; }
    internal abstract RecallReceiptsMap RecallReceipts { get; }
    internal abstract RecallDeliveriesMap RecallDeliveries { get; }
    internal abstract RecallAmbiguitiesMap RecallAmbiguities { get; }
}

internal abstract class WorkflowTables
{
    internal abstract WorkflowClockMap WorkflowClock { get; }
    internal abstract WorkflowDraftsMap WorkflowDrafts { get; }
    internal abstract WorkflowFilesMap WorkflowFiles { get; }
    internal abstract WorkflowRevisionsMap WorkflowRevisions { get; }
    internal abstract ProcedureTrialsMap ProcedureTrials { get; }
    internal abstract ProcedureDecisionsMap ProcedureDecisions { get; }
    internal abstract PendingPublicationsMap PendingPublications { get; }
    internal abstract ManagedPublicationsMap ManagedPublications { get; }
    internal abstract WorkflowHistoryMap WorkflowHistory { get; }
}
