namespace Orux.Core.Storage;

/// <summary>Groups the tables used for brain operations.</summary>
public abstract class BrainTables
{
    /// <summary>Gets the brain install storage contract.</summary>
    public abstract BrainInstallMap BrainInstall { get; }
    /// <summary>Gets the brain config storage contract.</summary>
    public abstract BrainConfigMap BrainConfig { get; }
    /// <summary>Gets the brain permits storage contract.</summary>
    public abstract BrainPermitsMap BrainPermits { get; }
    /// <summary>Gets the brain inbox storage contract.</summary>
    public abstract BrainInboxMap BrainInbox { get; }
    /// <summary>Gets the brain origins storage contract.</summary>
    public abstract BrainOriginsMap BrainOrigins { get; }
}

/// <summary>Groups the tables used for checkpoint operations.</summary>
public abstract class CheckpointTables
{
    /// <summary>Gets the execution checkpoints storage contract.</summary>
    public abstract ExecutionCheckpointsMap ExecutionCheckpoints { get; }
    /// <summary>Gets the operation receipts storage contract.</summary>
    public abstract OperationReceiptsMap OperationReceipts { get; }
}

/// <summary>Groups the tables used for context operations.</summary>
public abstract class ContextTables
{
    /// <summary>Gets the contexts storage contract.</summary>
    public abstract ContextsMap Contexts { get; }
    /// <summary>Gets the revisions storage contract.</summary>
    public abstract RevisionsMap Revisions { get; }
    /// <summary>Gets the context values storage contract.</summary>
    public abstract ContextValuesMap ContextValues { get; }
    /// <summary>Gets the reconciled storage contract.</summary>
    public abstract ReconciledMap Reconciled { get; }
    /// <summary>Gets the retired contexts storage contract.</summary>
    public abstract RetiredContextsMap RetiredContexts { get; }
}

/// <summary>Groups the tables used for conversation operations.</summary>
public abstract class ConversationTables
{
    /// <summary>Gets the attention limits storage contract.</summary>
    public abstract AttentionLimitsMap AttentionLimits { get; }
    /// <summary>Gets the dialogue turns storage contract.</summary>
    public abstract DialogueTurnsMap DialogueTurns { get; }
    /// <summary>Gets the dialogue exclusions storage contract.</summary>
    public abstract DialogueExclusionsMap DialogueExclusions { get; }
    /// <summary>Gets the focus routes storage contract.</summary>
    public abstract FocusRoutesMap FocusRoutes { get; }
    /// <summary>Gets the focus pins storage contract.</summary>
    public abstract FocusPinsMap FocusPins { get; }
    /// <summary>Gets the followup subjects storage contract.</summary>
    public abstract FollowupSubjectsMap FollowupSubjects { get; }
    /// <summary>Gets the working memory storage contract.</summary>
    public abstract WorkingMemoryMap WorkingMemory { get; }
    /// <summary>Gets the focus episodes storage contract.</summary>
    public abstract FocusEpisodesMap FocusEpisodes { get; }
    /// <summary>Gets the dialogue search storage contract.</summary>
    public abstract DialogueSearchMap DialogueSearch { get; }
    /// <summary>Gets the work drafts storage contract.</summary>
    public abstract WorkDraftsMap WorkDrafts { get; }
    /// <summary>Gets the work checkpoints storage contract.</summary>
    public abstract WorkCheckpointsMap WorkCheckpoints { get; }
    /// <summary>Gets the brain beliefs storage contract.</summary>
    public abstract BrainBeliefsMap BrainBeliefs { get; }
}

/// <summary>Groups the tables used for discovery operations.</summary>
public abstract class DiscoveryTables
{
    /// <summary>Gets the opportunity cues storage contract.</summary>
    public abstract OpportunityCuesMap OpportunityCues { get; }
    /// <summary>Gets the discovery config storage contract.</summary>
    public abstract DiscoveryConfigMap DiscoveryConfig { get; }
    /// <summary>Gets the discovery items storage contract.</summary>
    public abstract DiscoveryItemsMap DiscoveryItems { get; }
    /// <summary>Gets the discovery cues storage contract.</summary>
    public abstract DiscoveryCuesMap DiscoveryCues { get; }
    /// <summary>Gets the discovery members storage contract.</summary>
    public abstract DiscoveryMembersMap DiscoveryMembers { get; }
    /// <summary>Gets the discovery presented storage contract.</summary>
    public abstract DiscoveryPresentedMap DiscoveryPresented { get; }
    /// <summary>Gets the discovery signals storage contract.</summary>
    public abstract DiscoverySignalsMap DiscoverySignals { get; }
}

/// <summary>Groups the tables used for dispatch operations.</summary>
public abstract class DispatchTables
{
    /// <summary>Gets the external storage contract.</summary>
    public abstract ExternalMap External { get; }
    /// <summary>Gets the callbacks storage contract.</summary>
    public abstract CallbacksMap Callbacks { get; }
    /// <summary>Gets the local intents storage contract.</summary>
    public abstract LocalIntentsMap LocalIntents { get; }
    /// <summary>Gets the provider snapshots storage contract.</summary>
    public abstract ProviderSnapshotsMap ProviderSnapshots { get; }
    /// <summary>Gets the snapshot providers storage contract.</summary>
    public abstract SnapshotProvidersMap SnapshotProviders { get; }
    /// <summary>Gets the local calls storage contract.</summary>
    public abstract LocalCallsMap LocalCalls { get; }
    /// <summary>Gets the external decisions storage contract.</summary>
    public abstract ExternalDecisionsMap ExternalDecisions { get; }
    /// <summary>Gets the resource scopes storage contract.</summary>
    public abstract ResourceScopesMap ResourceScopes { get; }
    /// <summary>Gets the tool artifacts storage contract.</summary>
    public abstract ToolArtifactsMap ToolArtifacts { get; }
    /// <summary>Gets the tool approvals storage contract.</summary>
    public abstract ToolApprovalsMap ToolApprovals { get; }
    /// <summary>Gets the process results storage contract.</summary>
    public abstract ProcessResultsMap ProcessResults { get; }
}

/// <summary>Groups the tables used for document operations.</summary>
public abstract class DocumentTables
{
    /// <summary>Gets the document types storage contract.</summary>
    public abstract DocumentTypesMap DocumentTypes { get; }
    /// <summary>Gets the documents storage contract.</summary>
    public abstract DocumentsMap Documents { get; }
    /// <summary>Gets the document versions storage contract.</summary>
    public abstract DocumentVersionsMap DocumentVersions { get; }
    /// <summary>Gets the learned documents storage contract.</summary>
    public abstract LearnedDocumentsMap LearnedDocuments { get; }
    /// <summary>Gets the learning receipts storage contract.</summary>
    public abstract LearningReceiptsMap LearningReceipts { get; }
    /// <summary>Gets the learning reads storage contract.</summary>
    public abstract LearningReadsMap LearningReads { get; }
    /// <summary>Gets the learned types storage contract.</summary>
    public abstract LearnedTypesMap LearnedTypes { get; }
    /// <summary>Gets the document search storage contract.</summary>
    public abstract DocumentSearchMap DocumentSearch { get; }
    /// <summary>Gets the document exact storage contract.</summary>
    public abstract DocumentExactMap DocumentExact { get; }
    /// <summary>Gets the memory presentations storage contract.</summary>
    public abstract MemoryPresentationsMap MemoryPresentations { get; }
    /// <summary>Gets the memory terms storage contract.</summary>
    public abstract MemoryTermsMap MemoryTerms { get; }
    /// <summary>Gets the memory challenges storage contract.</summary>
    public abstract MemoryChallengesMap MemoryChallenges { get; }
    /// <summary>Gets the document embeddings storage contract.</summary>
    public abstract DocumentEmbeddingsMap DocumentEmbeddings { get; }
    /// <summary>Gets the approved references storage contract.</summary>
    public abstract ApprovedReferencesMap ApprovedReferences { get; }
    /// <summary>Gets the reference reads storage contract.</summary>
    public abstract ReferenceReadsMap ReferenceReads { get; }
    /// <summary>Gets the reference citations storage contract.</summary>
    public abstract ReferenceCitationsMap ReferenceCitations { get; }
}

/// <summary>Groups the tables used for execution operations.</summary>
public abstract class ExecutionTables
{
    /// <summary>Gets the runs storage contract.</summary>
    public abstract RunsMap Runs { get; }
    /// <summary>Gets the mutation receipts storage contract.</summary>
    public abstract MutationReceiptsMap MutationReceipts { get; }
    /// <summary>Gets the resolutions storage contract.</summary>
    public abstract ResolutionsMap Resolutions { get; }
    /// <summary>Gets the inbox storage contract.</summary>
    public abstract InboxMap Inbox { get; }
    /// <summary>Gets the annotations storage contract.</summary>
    public abstract AnnotationsMap Annotations { get; }
    /// <summary>Gets the metrics storage contract.</summary>
    public abstract MetricsMap Metrics { get; }
    /// <summary>Gets the invocations storage contract.</summary>
    public abstract InvocationsMap Invocations { get; }
    /// <summary>Gets the workflow subscriptions storage contract.</summary>
    public abstract WorkflowSubscriptionsMap WorkflowSubscriptions { get; }
    /// <summary>Gets the block questions storage contract.</summary>
    public abstract BlockQuestionsMap BlockQuestions { get; }
    /// <summary>Gets the activity occurrences storage contract.</summary>
    public abstract ActivityOccurrencesMap ActivityOccurrences { get; }
    /// <summary>Gets the occurrence evidence storage contract.</summary>
    public abstract OccurrenceEvidenceMap OccurrenceEvidence { get; }
    /// <summary>Gets the block values storage contract.</summary>
    public abstract BlockValuesMap BlockValues { get; }
    /// <summary>Gets the evidence payloads storage contract.</summary>
    public abstract EvidencePayloadsMap EvidencePayloads { get; }
    /// <summary>Gets the execution catalog storage contract.</summary>
    public abstract ExecutionCatalogMap ExecutionCatalog { get; }
    /// <summary>Gets the dispatching storage contract.</summary>
    public abstract DispatchingMap Dispatching { get; }
}

/// <summary>Groups the tables used for grant operations.</summary>
public abstract class GrantTables
{
    /// <summary>Gets the bearer grants storage contract.</summary>
    public abstract BearerGrantsMap BearerGrants { get; }
    /// <summary>Gets the custom brain grants storage contract.</summary>
    public abstract CustomBrainGrantsMap CustomBrainGrants { get; }
    /// <summary>Gets the command grants storage contract.</summary>
    public abstract CommandGrantsMap CommandGrants { get; }
    /// <summary>Gets the grant runs storage contract.</summary>
    public abstract GrantRunsMap GrantRuns { get; }
    /// <summary>Gets the grant audit storage contract.</summary>
    public abstract GrantAuditMap GrantAudit { get; }
}

/// <summary>Groups the tables used for memory operations.</summary>
public abstract class MemoryTables
{
    /// <summary>Gets the operator memories storage contract.</summary>
    public abstract OperatorMemoriesMap OperatorMemories { get; }
    /// <summary>Gets the memory revisions storage contract.</summary>
    public abstract MemoryRevisionsMap MemoryRevisions { get; }
    /// <summary>Gets the memory search storage contract.</summary>
    public abstract MemorySearchMap MemorySearch { get; }
}

/// <summary>Groups the tables used for promise operations.</summary>
public abstract class PromiseTables
{
    /// <summary>Gets the brain promises storage contract.</summary>
    public abstract BrainPromisesMap BrainPromises { get; }
    /// <summary>Gets the forecast links storage contract.</summary>
    public abstract ForecastLinksMap ForecastLinks { get; }
    /// <summary>Gets the forecast intentions storage contract.</summary>
    public abstract ForecastIntentionsMap ForecastIntentions { get; }
}

/// <summary>Groups the tables used for relationship operations.</summary>
public abstract class RelationshipTables
{
    /// <summary>Gets the exchange links storage contract.</summary>
    public abstract ExchangeLinksMap ExchangeLinks { get; }
    /// <summary>Gets the relationship changes storage contract.</summary>
    public abstract RelationshipChangesMap RelationshipChanges { get; }
    /// <summary>Gets the graph cursor storage contract.</summary>
    public abstract GraphCursorMap GraphCursor { get; }
    /// <summary>Gets the relationship reviews storage contract.</summary>
    public abstract RelationshipReviewsMap RelationshipReviews { get; }
    /// <summary>Gets the document edges storage contract.</summary>
    public abstract DocumentEdgesMap DocumentEdges { get; }
}

/// <summary>Groups the tables used for session operations.</summary>
public abstract class SessionTables
{
    /// <summary>Gets the sessions storage contract.</summary>
    public abstract SessionsMap Sessions { get; }
    /// <summary>Gets the preferences storage contract.</summary>
    public abstract PreferencesMap Preferences { get; }
    /// <summary>Gets the session providers storage contract.</summary>
    public abstract SessionProvidersMap SessionProviders { get; }
    /// <summary>Gets the workspace usage storage contract.</summary>
    public abstract WorkspaceUsageMap WorkspaceUsage { get; }
    /// <summary>Gets the child sessions storage contract.</summary>
    public abstract ChildSessionsMap ChildSessions { get; }
    /// <summary>Gets the checkouts storage contract.</summary>
    public abstract CheckoutsMap Checkouts { get; }
    /// <summary>Gets the checkout requests storage contract.</summary>
    public abstract CheckoutRequestsMap CheckoutRequests { get; }
}

/// <summary>Groups the tables used for task operations.</summary>
public abstract class TaskTables
{
    /// <summary>Gets the task events storage contract.</summary>
    public abstract TaskEventsMap TaskEvents { get; }
    /// <summary>Gets the task updates storage contract.</summary>
    public abstract TaskUpdatesMap TaskUpdates { get; }
}

/// <summary>Groups the tables used for usage operations.</summary>
public abstract class UsageTables
{
    /// <summary>Gets the attempts storage contract.</summary>
    public abstract AttemptsMap Attempts { get; }
    /// <summary>Gets the budget waits storage contract.</summary>
    public abstract BudgetWaitsMap BudgetWaits { get; }
    /// <summary>Gets the operating admissions storage contract.</summary>
    public abstract OperatingAdmissionsMap OperatingAdmissions { get; }
    /// <summary>Gets the operating periods storage contract.</summary>
    public abstract OperatingPeriodsMap OperatingPeriods { get; }
    /// <summary>Gets the operating holds storage contract.</summary>
    public abstract OperatingHoldsMap OperatingHolds { get; }
    /// <summary>Gets the weekly charges storage contract.</summary>
    public abstract WeeklyChargesMap WeeklyCharges { get; }
    /// <summary>Gets the model evidence storage contract.</summary>
    public abstract ModelEvidenceMap ModelEvidence { get; }
    /// <summary>Gets the recall receipts storage contract.</summary>
    public abstract RecallReceiptsMap RecallReceipts { get; }
    /// <summary>Gets the recall deliveries storage contract.</summary>
    public abstract RecallDeliveriesMap RecallDeliveries { get; }
    /// <summary>Gets the recall ambiguities storage contract.</summary>
    public abstract RecallAmbiguitiesMap RecallAmbiguities { get; }
}

/// <summary>Groups the tables used for workflow operations.</summary>
public abstract class WorkflowTables
{
    /// <summary>Gets the workflow clock storage contract.</summary>
    public abstract WorkflowClockMap WorkflowClock { get; }
    /// <summary>Gets the workflow drafts storage contract.</summary>
    public abstract WorkflowDraftsMap WorkflowDrafts { get; }
    /// <summary>Gets the workflow files storage contract.</summary>
    public abstract WorkflowFilesMap WorkflowFiles { get; }
    /// <summary>Gets the workflow revisions storage contract.</summary>
    public abstract WorkflowRevisionsMap WorkflowRevisions { get; }
    /// <summary>Gets the procedure trials storage contract.</summary>
    public abstract ProcedureTrialsMap ProcedureTrials { get; }
    /// <summary>Gets the procedure decisions storage contract.</summary>
    public abstract ProcedureDecisionsMap ProcedureDecisions { get; }
    /// <summary>Gets the pending publications storage contract.</summary>
    public abstract PendingPublicationsMap PendingPublications { get; }
    /// <summary>Gets the managed publications storage contract.</summary>
    public abstract ManagedPublicationsMap ManagedPublications { get; }
    /// <summary>Gets the workflow history storage contract.</summary>
    public abstract WorkflowHistoryMap WorkflowHistory { get; }
}
