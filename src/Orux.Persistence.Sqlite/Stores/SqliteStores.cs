namespace Orux.Persistence.Sqlite;

internal sealed class SqliteBrainStore(SqliteWriteContext db) : BrainTables
{
    public override SqliteBrainInstallMap BrainInstall { get; } = new(db);
    public override SqliteBrainConfigMap BrainConfig { get; } = new(db);
    public override SqliteBrainPermitsMap BrainPermits { get; } = new(db);
    public override SqliteBrainInboxMap BrainInbox { get; } = new(db);
    public override SqliteBrainOriginsMap BrainOrigins { get; } = new(db);
}

internal sealed class SqliteCheckpointStore(SqliteWriteContext db) : CheckpointTables
{
    public override SqliteExecutionCheckpointsMap ExecutionCheckpoints { get; } = new(db);
    public override SqliteOperationReceiptsMap OperationReceipts { get; } = new(db);
}

internal sealed class SqliteContextStore(SqliteWriteContext db) : ContextTables
{
    public override SqliteContextsMap Contexts { get; } = new(db);
    public override SqliteRevisionsMap Revisions { get; } = new(db);
    public override SqliteContextValuesMap ContextValues { get; } = new(db);
    public override SqliteReconciledMap Reconciled { get; } = new(db);
    public override SqliteRetiredContextsMap RetiredContexts { get; } = new(db);
}

internal sealed class SqliteConversationStore(SqliteWriteContext db) : ConversationTables
{
    public override SqliteAttentionLimitsMap AttentionLimits { get; } = new(db);
    public override SqliteDialogueTurnsMap DialogueTurns { get; } = new(db);
    public override SqliteDialogueExclusionsMap DialogueExclusions { get; } = new(db);
    public override SqliteFocusRoutesMap FocusRoutes { get; } = new(db);
    public override SqliteFocusPinsMap FocusPins { get; } = new(db);
    public override SqliteFollowupSubjectsMap FollowupSubjects { get; } = new(db);
    public override SqliteWorkingMemoryMap WorkingMemory { get; } = new(db);
    public override SqliteFocusEpisodesMap FocusEpisodes { get; } = new(db);
    public override SqliteDialogueSearchMap DialogueSearch { get; } = new(db);
    public override SqliteWorkDraftsMap WorkDrafts { get; } = new(db);
    public override SqliteWorkCheckpointsMap WorkCheckpoints { get; } = new(db);
    public override SqliteBrainBeliefsMap BrainBeliefs { get; } = new(db);
}

internal sealed class SqliteDiscoveryStore(SqliteWriteContext db) : DiscoveryTables
{
    public override SqliteOpportunityCuesMap OpportunityCues { get; } = new(db);
    public override SqliteDiscoveryConfigMap DiscoveryConfig { get; } = new(db);
    public override SqliteDiscoveryItemsMap DiscoveryItems { get; } = new(db);
    public override SqliteDiscoveryCuesMap DiscoveryCues { get; } = new(db);
    public override SqliteDiscoveryMembersMap DiscoveryMembers { get; } = new(db);
    public override SqliteDiscoveryPresentedMap DiscoveryPresented { get; } = new(db);
    public override SqliteDiscoverySignalsMap DiscoverySignals { get; } = new(db);
}

internal sealed class SqliteDispatchStore(SqliteWriteContext db) : DispatchTables
{
    public override SqliteExternalMap External { get; } = new(db);
    public override SqliteCallbacksMap Callbacks { get; } = new(db);
    public override SqliteLocalIntentsMap LocalIntents { get; } = new(db);
    public override SqliteProviderSnapshotsMap ProviderSnapshots { get; } = new(db);
    public override SqliteSnapshotProvidersMap SnapshotProviders { get; } = new(db);
    public override SqliteLocalCallsMap LocalCalls { get; } = new(db);
    public override SqliteExternalDecisionsMap ExternalDecisions { get; } = new(db);
    public override SqliteResourceScopesMap ResourceScopes { get; } = new(db);
    public override SqliteToolArtifactsMap ToolArtifacts { get; } = new(db);
    public override SqliteToolApprovalsMap ToolApprovals { get; } = new(db);
    public override SqliteProcessResultsMap ProcessResults { get; } = new(db);
}

internal sealed class SqliteDocumentStore(SqliteWriteContext db) : DocumentTables
{
    public override SqliteDocumentTypesMap DocumentTypes { get; } = new(db);
    public override SqliteDocumentsMap Documents { get; } = new(db);
    public override SqliteDocumentVersionsMap DocumentVersions { get; } = new(db);
    public override SqliteLearnedDocumentsMap LearnedDocuments { get; } = new(db);
    public override SqliteLearningReceiptsMap LearningReceipts { get; } = new(db);
    public override SqliteLearningReadsMap LearningReads { get; } = new(db);
    public override SqliteLearnedTypesMap LearnedTypes { get; } = new(db);
    public override SqliteDocumentSearchMap DocumentSearch { get; } = new(db);
    public override SqliteDocumentExactMap DocumentExact { get; } = new(db);
    public override SqliteMemoryPresentationsMap MemoryPresentations { get; } = new(db);
    public override SqliteMemoryTermsMap MemoryTerms { get; } = new(db);
    public override SqliteMemoryChallengesMap MemoryChallenges { get; } = new(db);
    public override SqliteDocumentEmbeddingsMap DocumentEmbeddings { get; } = new(db);
    public override SqliteApprovedReferencesMap ApprovedReferences { get; } = new(db);
    public override SqliteReferenceReadsMap ReferenceReads { get; } = new(db);
    public override SqliteReferenceCitationsMap ReferenceCitations { get; } = new(db);
}

internal sealed class SqliteExecutionStore(SqliteWriteContext db) : ExecutionTables
{
    public override SqliteRunsMap Runs { get; } = new(db);
    public override SqliteMutationReceiptsMap MutationReceipts { get; } = new(db);
    public override SqliteResolutionsMap Resolutions { get; } = new(db);
    public override SqliteInboxMap Inbox { get; } = new(db);
    public override SqliteAnnotationsMap Annotations { get; } = new(db);
    public override SqliteMetricsMap Metrics { get; } = new(db);
    public override SqliteInvocationsMap Invocations { get; } = new(db);
    public override SqliteWorkflowSubscriptionsMap WorkflowSubscriptions { get; } = new(db);
    public override SqliteBlockQuestionsMap BlockQuestions { get; } = new(db);
    public override SqliteActivityOccurrencesMap ActivityOccurrences { get; } = new(db);
    public override SqliteOccurrenceEvidenceMap OccurrenceEvidence { get; } = new(db);
    public override SqliteBlockValuesMap BlockValues { get; } = new(db);
    public override SqliteEvidencePayloadsMap EvidencePayloads { get; } = new(db);
    public override SqliteExecutionCatalogMap ExecutionCatalog { get; } = new(db);
    public override SqliteDispatchingMap Dispatching { get; } = new(db);
}

internal sealed class SqliteGrantStore(SqliteWriteContext db) : GrantTables
{
    public override SqliteBearerGrantsMap BearerGrants { get; } = new(db);
    public override SqliteCustomBrainGrantsMap CustomBrainGrants { get; } = new(db);
    public override SqliteCommandGrantsMap CommandGrants { get; } = new(db);
    public override SqliteGrantRunsMap GrantRuns { get; } = new(db);
    public override SqliteGrantAuditMap GrantAudit { get; } = new(db);
}

internal sealed class SqliteMemoryStore(SqliteWriteContext db) : MemoryTables
{
    public override SqliteOperatorMemoriesMap OperatorMemories { get; } = new(db);
    public override SqliteMemoryRevisionsMap MemoryRevisions { get; } = new(db);
    public override SqliteMemorySearchMap MemorySearch { get; } = new(db);
}

internal sealed class SqlitePromiseStore(SqliteWriteContext db) : PromiseTables
{
    public override SqliteBrainPromisesMap BrainPromises { get; } = new(db);
    public override SqliteForecastLinksMap ForecastLinks { get; } = new(db);
    public override SqliteForecastIntentionsMap ForecastIntentions { get; } = new(db);
}

internal sealed class SqliteRelationshipStore(SqliteWriteContext db) : RelationshipTables
{
    public override SqliteExchangeLinksMap ExchangeLinks { get; } = new(db);
    public override SqliteRelationshipChangesMap RelationshipChanges { get; } = new(db);
    public override SqliteGraphCursorMap GraphCursor { get; } = new(db);
    public override SqliteRelationshipReviewsMap RelationshipReviews { get; } = new(db);
    public override SqliteDocumentEdgesMap DocumentEdges { get; } = new(db);
}

internal sealed class SqliteSessionStore(SqliteWriteContext db) : SessionTables
{
    public override SqliteSessionsMap Sessions { get; } = new(db);
    public override SqlitePreferencesMap Preferences { get; } = new(db);
    public override SqliteSessionProvidersMap SessionProviders { get; } = new(db);
    public override SqliteWorkspaceUsageMap WorkspaceUsage { get; } = new(db);
    public override SqliteChildSessionsMap ChildSessions { get; } = new(db);
    public override SqliteCheckoutsMap Checkouts { get; } = new(db);
    public override SqliteCheckoutRequestsMap CheckoutRequests { get; } = new(db);
}

internal sealed class SqliteTaskStore(SqliteWriteContext db) : TaskTables
{
    public override SqliteTaskEventsMap TaskEvents { get; } = new(db);
    public override SqliteTaskUpdatesMap TaskUpdates { get; } = new(db);
}

internal sealed class SqliteUsageStore(SqliteWriteContext db) : UsageTables
{
    public override SqliteAttemptsMap Attempts { get; } = new(db);
    public override SqliteBudgetWaitsMap BudgetWaits { get; } = new(db);
    public override SqliteOperatingAdmissionsMap OperatingAdmissions { get; } = new(db);
    public override SqliteOperatingPeriodsMap OperatingPeriods { get; } = new(db);
    public override SqliteOperatingHoldsMap OperatingHolds { get; } = new(db);
    public override SqliteWeeklyChargesMap WeeklyCharges { get; } = new(db);
    public override SqliteModelEvidenceMap ModelEvidence { get; } = new(db);
    public override SqliteRecallReceiptsMap RecallReceipts { get; } = new(db);
    public override SqliteRecallDeliveriesMap RecallDeliveries { get; } = new(db);
    public override SqliteRecallAmbiguitiesMap RecallAmbiguities { get; } = new(db);
}

internal sealed class SqliteWorkflowStore(SqliteWriteContext db) : WorkflowTables
{
    public override SqliteWorkflowClockMap WorkflowClock { get; } = new(db);
    public override SqliteWorkflowDraftsMap WorkflowDrafts { get; } = new(db);
    public override SqliteWorkflowFilesMap WorkflowFiles { get; } = new(db);
    public override SqliteWorkflowRevisionsMap WorkflowRevisions { get; } = new(db);
    public override SqliteProcedureTrialsMap ProcedureTrials { get; } = new(db);
    public override SqliteProcedureDecisionsMap ProcedureDecisions { get; } = new(db);
    public override SqlitePendingPublicationsMap PendingPublications { get; } = new(db);
    public override SqliteManagedPublicationsMap ManagedPublications { get; } = new(db);
    public override SqliteWorkflowHistoryMap WorkflowHistory { get; } = new(db);
}
