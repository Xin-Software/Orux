namespace Orux.Persistence.Sqlite;

internal sealed class ConversationStore(SqliteWriteContext db)
{
    internal AttentionLimitsMap AttentionLimits { get; } = new(db);
    internal DialogueTurnsMap DialogueTurns { get; } = new(db);
    internal DialogueExclusionsMap DialogueExclusions { get; } = new(db);
    internal FocusRoutesMap FocusRoutes { get; } = new(db);
    internal FocusPinsMap FocusPins { get; } = new(db);
    internal FollowupSubjectsMap FollowupSubjects { get; } = new(db);
    internal WorkingMemoryMap WorkingMemory { get; } = new(db);
    internal FocusEpisodesMap FocusEpisodes { get; } = new(db);
    internal DialogueSearchMap DialogueSearch { get; } = new(db);
    internal DialoguePositionsMap DialoguePositions { get; } = new(db);
    internal WorkDraftsMap WorkDrafts { get; } = new(db);
    internal WorkCheckpointsMap WorkCheckpoints { get; } = new(db);
    internal BrainBeliefsMap BrainBeliefs { get; } = new(db);
}
