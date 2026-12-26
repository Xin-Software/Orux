namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainStore(SqliteWriteContext db) : BrainTables
{
    internal override SqliteBrainInstallMap BrainInstall { get; } = new(db);
    internal override SqliteBrainConfigMap BrainConfig { get; } = new(db);
    internal override SqliteBrainPermitsMap BrainPermits { get; } = new(db);
    internal override SqliteBrainInboxMap BrainInbox { get; } = new(db);
    internal override SqliteBrainOriginsMap BrainOrigins { get; } = new(db);
}

internal sealed class SqliteCheckpointStore(SqliteWriteContext db) : CheckpointTables
{
    internal override SqliteExecutionCheckpointsMap ExecutionCheckpoints { get; } = new(db);
    internal override SqliteOperationReceiptsMap OperationReceipts { get; } = new(db);
}

internal sealed class SqliteContextStore(SqliteWriteContext db) : ContextTables
{
    internal override SqliteContextsMap Contexts { get; } = new(db);
    internal override SqliteRevisionsMap Revisions { get; } = new(db);
    internal override SqliteContextValuesMap ContextValues { get; } = new(db);
    internal override SqliteReconciledMap Reconciled { get; } = new(db);
    internal override SqliteRetiredContextsMap RetiredContexts { get; } = new(db);
}

internal sealed class SqliteConversationStore(SqliteWriteContext db) : ConversationTables
{
    internal override SqliteAttentionLimitsMap AttentionLimits { get; } = new(db);
    internal override SqliteDialogueTurnsMap DialogueTurns { get; } = new(db);
    internal override SqliteDialogueExclusionsMap DialogueExclusions { get; } = new(db);
    internal override SqliteFocusRoutesMap FocusRoutes { get; } = new(db);
    internal override SqliteFocusPinsMap FocusPins { get; } = new(db);
    internal override SqliteFollowupSubjectsMap FollowupSubjects { get; } = new(db);
    internal override SqliteWorkingMemoryMap WorkingMemory { get; } = new(db);
    internal override SqliteFocusEpisodesMap FocusEpisodes { get; } = new(db);
    internal override SqliteDialogueSearchMap DialogueSearch { get; } = new(db);
    internal override SqliteWorkDraftsMap WorkDrafts { get; } = new(db);
    internal override SqliteWorkCheckpointsMap WorkCheckpoints { get; } = new(db);
    internal override SqliteBrainBeliefsMap BrainBeliefs { get; } = new(db);
}

internal sealed class SqliteDiscoveryStore(SqliteWriteContext db) : DiscoveryTables
{
    internal override SqliteOpportunityCuesMap OpportunityCues { get; } = new(db);
    internal override SqliteDiscoveryConfigMap DiscoveryConfig { get; } = new(db);
    internal override SqliteDiscoveryItemsMap DiscoveryItems { get; } = new(db);
    internal override SqliteDiscoveryCuesMap DiscoveryCues { get; } = new(db);
    internal override SqliteDiscoveryMembersMap DiscoveryMembers { get; } = new(db);
    internal override SqliteDiscoveryPresentedMap DiscoveryPresented { get; } = new(db);
    internal override SqliteDiscoverySignalsMap DiscoverySignals { get; } = new(db);
}

internal sealed class SqliteDispatchStore(SqliteWriteContext db) : DispatchTables
{
    internal override SqliteExternalMap External { get; } = new(db);
    internal override SqliteCallbacksMap Callbacks { get; } = new(db);
    internal override SqliteLocalIntentsMap LocalIntents { get; } = new(db);
    internal override SqliteProviderSnapshotsMap ProviderSnapshots { get; } = new(db);
    internal override SqliteSnapshotProvidersMap SnapshotProviders { get; } = new(db);
    internal override SqliteLocalCallsMap LocalCalls { get; } = new(db);
    internal override SqliteExternalDecisionsMap ExternalDecisions { get; } = new(db);
    internal override SqliteResourceScopesMap ResourceScopes { get; } = new(db);
    internal override SqliteToolArtifactsMap ToolArtifacts { get; } = new(db);
    internal override SqliteToolApprovalsMap ToolApprovals { get; } = new(db);
    internal override SqliteProcessResultsMap ProcessResults { get; } = new(db);
}

internal sealed class SqliteDocumentStore(SqliteWriteContext db) : DocumentTables
{
    internal override SqliteDocumentTypesMap DocumentTypes { get; } = new(db);
    internal override SqliteDocumentsMap Documents { get; } = new(db);
    internal override SqliteDocumentVersionsMap DocumentVersions { get; } = new(db);
    internal override SqliteLearnedDocumentsMap LearnedDocuments { get; } = new(db);
    internal override SqliteLearningReceiptsMap LearningReceipts { get; } = new(db);
    internal override SqliteLearningReadsMap LearningReads { get; } = new(db);
    internal override SqliteLearnedTypesMap LearnedTypes { get; } = new(db);
    internal override SqliteDocumentSearchMap DocumentSearch { get; } = new(db);
    internal override SqliteDocumentExactMap DocumentExact { get; } = new(db);
    internal override SqliteMemoryPresentationsMap MemoryPresentations { get; } = new(db);
    internal override SqliteMemoryTermsMap MemoryTerms { get; } = new(db);
    internal override SqliteMemoryChallengesMap MemoryChallenges { get; } = new(db);
    internal override SqliteDocumentEmbeddingsMap DocumentEmbeddings { get; } = new(db);
    internal override SqliteApprovedReferencesMap ApprovedReferences { get; } = new(db);
    internal override SqliteReferenceReadsMap ReferenceReads { get; } = new(db);
    internal override SqliteReferenceCitationsMap ReferenceCitations { get; } = new(db);
}

internal sealed class SqliteExecutionStore(SqliteWriteContext db) : ExecutionTables
{
    internal override SqliteRunsMap Runs { get; } = new(db);
    internal override SqliteMutationReceiptsMap MutationReceipts { get; } = new(db);
    internal override SqliteResolutionsMap Resolutions { get; } = new(db);
    internal override SqliteInboxMap Inbox { get; } = new(db);
    internal override SqliteAnnotationsMap Annotations { get; } = new(db);
    internal override SqliteMetricsMap Metrics { get; } = new(db);
    internal override SqliteInvocationsMap Invocations { get; } = new(db);
    internal override SqliteWorkflowSubscriptionsMap WorkflowSubscriptions { get; } = new(db);
    internal override SqliteBlockQuestionsMap BlockQuestions { get; } = new(db);
    internal override SqliteActivityOccurrencesMap ActivityOccurrences { get; } = new(db);
    internal override SqliteOccurrenceEvidenceMap OccurrenceEvidence { get; } = new(db);
    internal override SqliteBlockValuesMap BlockValues { get; } = new(db);
    internal override SqliteEvidencePayloadsMap EvidencePayloads { get; } = new(db);
    internal override SqliteExecutionCatalogMap ExecutionCatalog { get; } = new(db);
    internal override SqliteDispatchingMap Dispatching { get; } = new(db);
}

internal sealed class SqliteGrantStore(SqliteWriteContext db) : GrantTables
{
    internal override SqliteBearerGrantsMap BearerGrants { get; } = new(db);
    internal override SqliteCustomBrainGrantsMap CustomBrainGrants { get; } = new(db);
    internal override SqliteCommandGrantsMap CommandGrants { get; } = new(db);
    internal override SqliteGrantRunsMap GrantRuns { get; } = new(db);
    internal override SqliteGrantAuditMap GrantAudit { get; } = new(db);
}

internal sealed class SqliteMemoryStore(SqliteWriteContext db) : MemoryTables
{
    internal override SqliteOperatorMemoriesMap OperatorMemories { get; } = new(db);
    internal override SqliteMemoryRevisionsMap MemoryRevisions { get; } = new(db);
    internal override SqliteMemorySearchMap MemorySearch { get; } = new(db);
}

internal sealed class SqlitePromiseStore(SqliteWriteContext db) : PromiseTables
{
    internal override SqliteBrainPromisesMap BrainPromises { get; } = new(db);
    internal override SqliteForecastLinksMap ForecastLinks { get; } = new(db);
    internal override SqliteForecastIntentionsMap ForecastIntentions { get; } = new(db);
}

internal sealed class SqliteRelationshipStore(SqliteWriteContext db) : RelationshipTables
{
    internal override SqliteExchangeLinksMap ExchangeLinks { get; } = new(db);
    internal override SqliteRelationshipChangesMap RelationshipChanges { get; } = new(db);
    internal override SqliteGraphCursorMap GraphCursor { get; } = new(db);
    internal override SqliteRelationshipReviewsMap RelationshipReviews { get; } = new(db);
    internal override SqliteDocumentEdgesMap DocumentEdges { get; } = new(db);
}

internal sealed class SqliteSessionStore(SqliteWriteContext db) : SessionTables
{
    internal override SqliteSessionsMap Sessions { get; } = new(db);
    internal override SqlitePreferencesMap Preferences { get; } = new(db);
    internal override SqliteSessionProvidersMap SessionProviders { get; } = new(db);
    internal override SqliteWorkspaceUsageMap WorkspaceUsage { get; } = new(db);
    internal override SqliteChildSessionsMap ChildSessions { get; } = new(db);
    internal override SqliteCheckoutsMap Checkouts { get; } = new(db);
    internal override SqliteCheckoutRequestsMap CheckoutRequests { get; } = new(db);
}

internal sealed class SqliteTaskStore(SqliteWriteContext db) : TaskTables
{
    internal override SqliteTaskEventsMap TaskEvents { get; } = new(db);
    internal override SqliteTaskUpdatesMap TaskUpdates { get; } = new(db);
}

internal sealed class SqliteUsageStore(SqliteWriteContext db) : UsageTables
{
    internal override SqliteAttemptsMap Attempts { get; } = new(db);
    internal override SqliteBudgetWaitsMap BudgetWaits { get; } = new(db);
    internal override SqliteOperatingAdmissionsMap OperatingAdmissions { get; } = new(db);
    internal override SqliteOperatingPeriodsMap OperatingPeriods { get; } = new(db);
    internal override SqliteOperatingHoldsMap OperatingHolds { get; } = new(db);
    internal override SqliteWeeklyChargesMap WeeklyCharges { get; } = new(db);
    internal override SqliteModelEvidenceMap ModelEvidence { get; } = new(db);
    internal override SqliteRecallReceiptsMap RecallReceipts { get; } = new(db);
    internal override SqliteRecallDeliveriesMap RecallDeliveries { get; } = new(db);
    internal override SqliteRecallAmbiguitiesMap RecallAmbiguities { get; } = new(db);
}

internal sealed class SqliteWorkflowStore(SqliteWriteContext db) : WorkflowTables
{
    internal override SqliteWorkflowClockMap WorkflowClock { get; } = new(db);
    internal override SqliteWorkflowDraftsMap WorkflowDrafts { get; } = new(db);
    internal override SqliteWorkflowFilesMap WorkflowFiles { get; } = new(db);
    internal override SqliteWorkflowRevisionsMap WorkflowRevisions { get; } = new(db);
    internal override SqliteProcedureTrialsMap ProcedureTrials { get; } = new(db);
    internal override SqliteProcedureDecisionsMap ProcedureDecisions { get; } = new(db);
    internal override SqlitePendingPublicationsMap PendingPublications { get; } = new(db);
    internal override SqliteManagedPublicationsMap ManagedPublications { get; } = new(db);
    internal override SqliteWorkflowHistoryMap WorkflowHistory { get; } = new(db);
}
