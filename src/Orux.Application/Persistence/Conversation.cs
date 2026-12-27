namespace Orux.Application.Persistence;

/// <summary>Reads conversation projections.</summary>
public interface IConversationReader
{
    /// <summary>Returns limits for attention for attention limits.</summary>
    List<LimitsForAttentionProjection> LimitsForAttention();
    /// <summary>Returns activate dialogue for dialogue turns.</summary>
    List<ActivateDialogueProjection> ActivateDialogue(
        string thread,
        string? route,
        long seq);
    /// <summary>Returns dialogue seeds seq for dialogue turns.</summary>
    List<ExchangeProjection> DialogueSeedsSeq(
        string thread,
        string? route,
        string eventArg);
    /// <summary>Returns following turn for dialogue turns.</summary>
    List<ExchangeProjection> FollowingTurn(
        string thread,
        string? route,
        long after);
    /// <summary>Returns index dialogue links for dialogue turns.</summary>
    List<IndexDialogueLinksProjection> IndexDialogueLinks(long after);
    /// <summary>Returns link turns for dialogue turns.</summary>
    List<DialogueTurnsLinkTurnsProjection> LinkTurns(
        string thread,
        string? route,
        long seq,
        int limit,
        long? relatedSeq);
    /// <summary>Returns neighbours for dialogue turns.</summary>
    List<ExchangeProjection> Neighbours(string thread, string? route, long seq);
    /// <summary>Reads dialogue turns data for relationship history.</summary>
    long? ReadRelationshipHistory(string thread, string? route, string id);
    /// <summary>Reads dialogue turns data for review relationship.</summary>
    long? ReadReviewRelationship(string origin);
    /// <summary>Returns recent turns for dialogue turns.</summary>
    IEnumerable<RecentTurnsProjection> RecentTurns(
        string conversationId,
        string? route,
        int limit);
    /// <summary>Returns relationship history for dialogue turns.</summary>
    List<RelationshipHistoryProjection> RelationshipHistory(
        string newer,
        string older);
    /// <summary>Returns suggest correction for dialogue turns.</summary>
    List<SuggestCorrectionProjection> SuggestCorrection(
        string thread,
        string? route,
        long seq);
    /// <summary>Returns extract block for dialogue turns.</summary>
    List<ExtractBlockProjection> ExtractBlock(
        string thread,
        string? route,
        long start,
        long nextPosition,
        long middle,
        long end);
    /// <summary>Reads dialogue turns data for blocks.</summary>
    object? ReadBlocks(string thread, string? route);
    /// <summary>Reads dialogue turns data for closed block.</summary>
    long? ReadClosedBlock(string origin, int blockSize);
    /// <summary>Gets focus by event.</summary>
    object? GetFocusByEvent(string eventId);
    /// <summary>Gets objective by event.</summary>
    object? GetObjectiveByEvent(string eventId);
    /// <summary>Checks for matching event records in focus pins.</summary>
    long? HasEventFocusPins(string eventId);
    /// <summary>Reads focus pins data for fit attention.</summary>
    object? ReadFitAttention(string? current);
    /// <summary>Reads focus pins data for has explicit route.</summary>
    long? ReadHasExplicitRoute(string eventId);
    /// <summary>Reads focus pins data for retain episode.</summary>
    long? ReadRetainEpisode(string eventId, string runId);
    /// <summary>Reads focus pins data for route.</summary>
    object? ReadRoute(string eventId);
    /// <summary>Reads focus pins data for selected subject.</summary>
    long? ReadSelectedSubject(string eventId, string id, string? runId);
    /// <summary>Reads focus pins data for verify replacement.</summary>
    long? HasFocusPin(string id, string? activeEvent);
    /// <summary>Returns route focus for focus pins.</summary>
    List<RouteFocusProjection> RouteFocus(string eventId);
    /// <summary>Returns origin for followup subjects.</summary>
    List<OriginProjection> Origin(string key, string thread);
    /// <summary>Returns context history for working memory.</summary>
    List<ContextSummaryProjection> ContextSummaries(string id, bool archive);
    /// <summary>Finds subjects.</summary>
    List<FindSubjectsProjection> FindSubjects(string query, long offset);
    /// <summary>Gets level by identifier.</summary>
    object? GetLevelById(string id);
    /// <summary>Gets revision by identifier.</summary>
    object? GetRevisionById(string id);
    /// <summary>Returns older subjects for working memory.</summary>
    List<OlderSubjectsProjection> OlderSubjects(
        string? previous,
        int recentSubjects);
    /// <summary>Reads working memory data for attention.</summary>
    object? ReadAttentionWorkingMemory(string id);
    /// <summary>Reads working memory data for emergency cue.</summary>
    object? ReadEmergencyCue(string id);
    /// <summary>Reads working memory data for over capacity.</summary>
    long? ReadOverCapacity(long contexts, long detailBytes);
    /// <summary>Reads working memory data for subject count.</summary>
    object? ReadSubjectCount();
    /// <summary>Reads working memory data for verify replacement.</summary>
    long? ReadSummaryVersion(string id, long expected);
    /// <summary>Returns accesses for focus episodes.</summary>
    List<AccessesProjection> Accesses(string id);
    /// <summary>Returns attention cues for focus episodes.</summary>
    List<AttentionCuesProjection> AttentionCues(
        string? previous,
        int recentSubjects);
    /// <summary>Returns context history for focus episodes.</summary>
    List<FocusEpisodesContextHistoryProjection> ContextHistoryFocusEpisodes(
        string id,
        long after,
        bool archive,
        bool pendingOnly);
    /// <summary>Returns emergency cue for focus episodes.</summary>
    List<string> EmergencyCue(string id, int pageLimit);
    /// <summary>Returns experiences for focus episodes.</summary>
    List<ExperiencesProjection> Experiences(string id);
    /// <summary>Checks for matching event records in focus episodes.</summary>
    long? HasEventFocusEpisodes(string eventId);
    /// <summary>Reads focus episodes data for attention.</summary>
    IEnumerable<AttentionProjection> ReadAttentionFocusEpisodes(string id, int limit);
    /// <summary>Reads focus episodes data for consolidate.</summary>
    object? ReadConsolidate(string events);
    /// <summary>Reads focus episodes data for discovery sources.</summary>
    object? ReadDiscoverySources(string events);
    /// <summary>Reads focus episodes data for offer reduction.</summary>
    object? ReadOfferReduction(string id);
    /// <summary>Reads focus episodes data for previous subject.</summary>
    object? ReadPreviousSubject(string thread);
    /// <summary>Reads focus episodes data for retained run.</summary>
    object? ReadRetainedRun(string id);
    /// <summary>Returns related episodes for focus episodes.</summary>
    List<RelatedEpisodesProjection> RelatedEpisodes(
        string events,
        string topic,
        int limit);
    /// <summary>Replaces focus.</summary>
    List<string> ReplaceFocus(string id);
    /// <summary>Returns source edges for focus episodes.</summary>
    List<SourceEdgesProjection> SourceEdges(string eventId);
    /// <summary>Returns working contexts for focus episodes.</summary>
    List<WorkingContextsProjection> WorkingContexts(
        long limit,
        long offset,
        string? previous);
    /// <summary>Returns dialogue seeds for dialogue search.</summary>
    List<ExchangeProjection> DialogueSeeds(
        string thread,
        string? route,
        string phrase,
        int limit);
    /// <summary>Gets expected by run.</summary>
    object? GetExpectedByRun(string? runId);
    /// <summary>Returns current checkpoint for work checkpoints.</summary>
    List<CurrentCheckpointProjection> CurrentCheckpoint(
        string conversationId,
        string? route);
    /// <summary>Returns beliefs for brain beliefs.</summary>
    List<BeliefsProjection> Beliefs(int firstCharacter, string topic, long offset);
    /// <summary>Returns experience identifiers for brain beliefs.</summary>
    List<string> ExperienceIds(string id);
    /// <summary>Reads brain beliefs data for require new evidence.</summary>
    object? ReadRequireNewEvidence(string events, string topic);
    /// <summary>Reads brain beliefs data for require new evidence topic.</summary>
    long? ReadRequireNewEvidenceTopic(string topic);
    /// <summary>Returns recall beliefs for brain beliefs.</summary>
    List<RecallBeliefsProjection> RecallBeliefs(string text, int limit);
}

/// <summary>Persists conversation changes in the command transaction.</summary>
public interface IConversationStore : IConversationReader
{
    /// <summary>Updates attention limits data for limit attention.</summary>
    int UpdateLimitAttention(long contexts, long bytes);
    /// <summary>Inserts dialogue turns data for record dialogue.</summary>
    int InsertRecordDialogue(string eventId, string thread);
    /// <summary>Inserts dialogue exclusions data for attend.</summary>
    int InsertAttend(string eventArg);
    /// <summary>Inserts focus routes data for focus conversation.</summary>
    int InsertFocusConversation(string thread, string focus, string objective);
    /// <summary>Inserts focus pins data for pin focus.</summary>
    int InsertPinFocus(string eventArg, string objective, string fallback);
    /// <summary>Inserts focus pins data for pin followup.</summary>
    int InsertPinFollowup(string eventArg, string? focus, string? objective);
    /// <summary>Updates focus pins data for attend.</summary>
    int UpdateAttend(string? selectedRun, string eventId);
    /// <summary>Updates focus pins data for checkpoint experience.</summary>
    int UpdateCheckpointExperience(string eventId);
    /// <summary>Updates focus pins data for recall stimulus.</summary>
    int UpdateRecallStimulus(string? selectedRun, string eventId);
    /// <summary>Inserts followup subjects data for capture subject.</summary>
    int InsertCaptureSubject(string work, string run);
    /// <summary>Inserts working memory data for ensure subject.</summary>
    int InsertEnsureSubject(string id, string objective, string lastUse);
    /// <summary>Updates working memory data for store representation.</summary>
    int UpdateSummary(string id, string level, string summary);
    /// <summary>Inserts focus episodes data for record episode.</summary>
    int InsertRecordEpisode(
        string eventId,
        string focus,
        string reply,
        string lastUse,
        string objective);
    /// <summary>Updates focus episodes data for reduce focus.</summary>
    int UpdateReduceFocus(string id, string next);
    /// <summary>Updates focus episodes data for replace focus.</summary>
    int UpdateReplaceFocus(string id, string events, string level);
    /// <summary>Updates focus episodes data for store representation.</summary>
    int UpdateEpisode(string id);
    /// <summary>Deletes work drafts data for commit checkpoint.</summary>
    int DeleteCommitCheckpoint(string? runId);
    /// <summary>Inserts work drafts data for draft checkpoint.</summary>
    int InsertDraftCheckpoint(
        string? runId,
        string body,
        string eventId,
        long expected);
    /// <summary>Inserts work checkpoints data for save checkpoint.</summary>
    int InsertSaveCheckpoint(string eventId);
    /// <summary>Inserts brain beliefs data for consolidate.</summary>
    int InsertConsolidate(string eventArg, string topic, string events);
    /// <summary>Updates brain beliefs data for review belief.</summary>
    int UpdateReviewBelief(string decision, string topic, string eventArg);
    /// <summary>Updates brain beliefs data for review belief decision.</summary>
    int UpdateReviewBeliefDecision(string topic);

    /// <summary>Changes the focus only if the original run still owns the event.</summary>
    bool Save(ConversationFocus focus);
}
