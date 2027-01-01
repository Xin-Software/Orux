namespace Orux.Application.Persistence;

/// <summary>Reads conversation projections.</summary>
public interface IConversationReader
{
    /// <summary>Reads transition metadata in the supplied event order.</summary>
    List<ContextMarker> ContextTimeline(string[] events);
    /// <summary>Counts eligible exchanges before the oldest recovery address.</summary>
    int CountEarlierExchanges(string thread, long before);
    /// <summary>Reads only eligible local operator evidence in the specified range.</summary>
    List<ExperienceProjection> ExperiencePage(
        string? thread,
        long first,
        long last,
        int limit,
        bool compact = false,
        string? terms = null,
        bool earliest = false);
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
    bool HasDialogueTurn(string thread, string? route, string id);
    /// <summary>Reads dialogue turns data for review relationship.</summary>
    bool HasReviewedLink(string origin);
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
    long ReadBlocks(string thread, string? route);
    /// <summary>Reads dialogue turns data for closed block.</summary>
    bool IsBlockClosed(string origin, int blockSize);
    /// <summary>Gets focus by event.</summary>
    string? GetFocusByEvent(string eventId);
    /// <summary>Gets objective by event.</summary>
    string? GetObjectiveByEvent(string eventId);
    /// <summary>Checks for matching event records in focus pins.</summary>
    bool HasEventFocusPins(string eventId);
    /// <summary>Reads focus pins data for fit attention.</summary>
    string? ReadFitAttention(string? current);
    /// <summary>Has explicit route.</summary>
    bool HasExplicitRoute(string eventId);
    /// <summary>Reads focus pins data for retain episode.</summary>
    bool IsPinnedForRun(string eventId, string runId);
    /// <summary>Reads focus pins data for route.</summary>
    string? ReadRoute(string eventId);
    /// <summary>Reads focus pins data for selected subject.</summary>
    bool IsSelectedSubject(string eventId, string id, string? runId);
    /// <summary>Reads focus pins data for verify replacement.</summary>
    bool HasFocusPin(string id, string? activeEvent);
    /// <summary>Returns route focus for focus pins.</summary>
    List<RouteFocusProjection> RouteFocus(string eventId);
    /// <summary>Returns origin for followup subjects.</summary>
    List<OriginProjection> Origin(string key, string thread);
    /// <summary>Returns context history for working memory.</summary>
    List<ContextSummaryProjection> ContextSummaries(string id, bool archive);
    /// <summary>Finds subjects.</summary>
    List<FindSubjectsProjection> FindSubjects(string query, long offset);
    /// <summary>Gets level by identifier.</summary>
    string? GetLevelById(string id);
    /// <summary>Gets revision by identifier.</summary>
    long? GetRevisionById(string id);
    /// <summary>Returns older subjects for working memory.</summary>
    List<OlderSubjectsProjection> OlderSubjects(
        string? previous,
        int recentSubjects);
    /// <summary>Reads working memory data for attention.</summary>
    string? ReadAttentionWorkingMemory(string id);
    /// <summary>Reads working memory data for emergency cue.</summary>
    string? ReadEmergencyCue(string id);
    /// <summary>Exceeds capacity.</summary>
    bool ExceedsCapacity(long contexts, long detailBytes);
    /// <summary>Subject count.</summary>
    long SubjectCount();
    /// <summary>Reads working memory data for verify replacement.</summary>
    bool MatchesSummary(string id, long expected);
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
    bool HasEventFocusEpisodes(string eventId);
    /// <summary>Reads focus episodes data for attention.</summary>
    IEnumerable<AttentionProjection> ReadAttentionFocusEpisodes(string id, int limit);
    /// <summary>Reads focus episodes data for consolidate.</summary>
    long? ReadConsolidate(string events);
    /// <summary>Reads focus episodes data for discovery sources.</summary>
    long? ReadDiscoverySources(string events);
    /// <summary>Reads focus episodes data for offer reduction.</summary>
    string? ReadOfferReduction(string id);
    /// <summary>Reads focus episodes data for previous subject.</summary>
    string? ReadPreviousSubject(string thread);
    /// <summary>Reads focus episodes data for retained run.</summary>
    string? ReadRetainedRun(string id);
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
    long? GetExpectedByRun(string? runId);
    /// <summary>Returns current checkpoint for work checkpoints.</summary>
    List<CurrentCheckpointProjection> CurrentCheckpoint(
        string conversationId,
        string? route);
    /// <summary>Returns beliefs for brain beliefs.</summary>
    List<BeliefsProjection> Beliefs(int firstCharacter, string topic, long offset);
    /// <summary>Returns experience identifiers for brain beliefs.</summary>
    List<string> ExperienceIds(string id);
    /// <summary>Reads brain beliefs data for require new evidence.</summary>
    string? ReadRequireNewEvidence(string events, string topic);
    /// <summary>Reads brain beliefs data for require new evidence topic.</summary>
    bool HasPriorEvidence(string topic);
    /// <summary>Returns recall beliefs for brain beliefs.</summary>
    List<RecallBeliefsProjection> RecallBeliefs(string text, int limit);
}

/// <summary>Persists conversation changes in the command transaction.</summary>
public interface IConversationStore : IConversationReader
{
    /// <summary>Set attention limits.</summary>
    void SetAttentionLimits(long contexts, long bytes);
    /// <summary>Record dialogue.</summary>
    void RecordDialogue(string eventId, string thread);
    /// <summary>Exclude dialogue.</summary>
    void ExcludeDialogue(string eventArg);
    /// <summary>Focus conversation.</summary>
    void FocusConversation(string thread, string focus, string objective);
    /// <summary>Pin focus.</summary>
    void PinFocus(string eventArg, string objective, string fallback);
    /// <summary>Pin followup.</summary>
    void PinFollowup(string eventArg, string? focus, string? objective);
    /// <summary>Select focus.</summary>
    bool SelectFocus(string? selectedRun, string eventId);
    /// <summary>Mark evaluated.</summary>
    void MarkEvaluated(string eventId);
    /// <summary>Recall stimulus.</summary>
    int RecallStimulus(string? selectedRun, string eventId);
    /// <summary>Capture subject.</summary>
    void CaptureSubject(string work, string run);
    /// <summary>Ensure subject.</summary>
    void EnsureSubject(string id, string objective, string lastUse);
    /// <summary>Save summary.</summary>
    void SaveSummary(string id, string level, string summary);
    /// <summary>Record episode.</summary>
    void RecordEpisode(
        string eventId,
        string focus,
        string reply,
        string lastUse,
        string objective);
    /// <summary>Reduce focus.</summary>
    void ReduceFocus(string id, string next);
    /// <summary>Replace focus.</summary>
    void ReplaceFocus(string id, string events, string level);
    /// <summary>Archive focus.</summary>
    void ArchiveFocus(string id);
    /// <summary>Discard checkpoint draft.</summary>
    void DiscardCheckpointDraft(string? runId);
    /// <summary>Draft checkpoint.</summary>
    int DraftCheckpoint(
        string? runId,
        string body,
        string eventId,
        long expected);
    /// <summary>Save checkpoint.</summary>
    void SaveCheckpoint(string eventId);
    /// <summary>Record belief.</summary>
    void RecordBelief(string eventArg, string topic, string events);
    /// <summary>Decide belief.</summary>
    bool DecideBelief(string decision, string topic, string eventArg);
    /// <summary>Supersede belief.</summary>
    void SupersedeBelief(string topic);

    /// <summary>Changes the focus only if the original run still owns the event.</summary>
    bool Save(ConversationFocus focus);
}
