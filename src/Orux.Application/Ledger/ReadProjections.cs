using Orux.Core;
using System.Text.Json;
using static Orux.Application.Ledger.DiscoveryCycle;
using static Orux.Application.Ledger.MemoryRecallIndex;
using static Orux.Application.Ledger.LedgerConversation;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.LedgerSessions;
using static Orux.Application.Ledger.EffortHistory;
using static Orux.Application.Ledger.WorkflowCalls;

namespace Orux.Application.Ledger;

internal interface IBeliefRevisionProjection
{
    string CheckCandidate(string id, string reply);
}

internal interface IBrainStimulusProjection
{
    string Stimulus(
        BrainReceipt next,
        object? history,
        Candidate[] selection,
        object? consultation = null,
        bool semanticComplete = false);
}

internal interface IConversationAttentionProjection
{
    object? DialogueAttention(BrainReceipt item, BrainSettings settings);
    HistoryPage NewSubject(string id, BrainReceipt? item);
    bool SelectedSubject(BrainReceipt item, string id);
    bool HasSubject(string eventId);
    object OlderSubjects(string? previous);
    List<Focus> WorkingContexts(
        long offset = 0,
        long limit = 64,
        string? previous = null);
    object FindSubjects(string query, long offset);
    object ReadAttention(BrainReceipt item, int limit);
}

internal interface IDiscoveryCycleProjection
{
    object Assessments(string query);
    List<LinkTurn> LinkTurns(BrainReceipt item);
    List<Relationship> PairLinks(LinkTurn newer, LinkTurn older);
    object InvestigationCosts();
}

internal interface IEffortHistoryProjection
{
    object ExecutionPressure(string run);
    List<PriorWork> RecentWork(string current, string profile);
    Effort ExperienceEffort(string? origin, string? task = null);
    bool CanCompareEffort(BrainReceipt item);
}

internal interface IExperimentReviewsProjection
{
    string? ExperimentReference(BrainReceipt item);
    object[] ActivePredictions(BrainReceipt item, string? subject);
}

internal interface IAccountingProjection
{
    ExecutionLimits Limits { get; }
    long RecentDiscoveryRequests();
    object HeldWork();
    long Period();
    Balance ReadBalance(long period);
    Usage UsageForRun(
        string run,
        bool inclusive = false);
}

internal interface IConversationProjection
{
    string? Route(string eventId);
    List<Extract> ExtractBlock(string thread, string? route, long end, long size);
    object? DiscoveryBlock(BrainReceipt item);
    CheckpointNote? CurrentCheckpoint(BrainReceipt item);
}

internal interface ISessionsProjection
{
    string ContextId(string run, string? block = null);
    string SessionRun(string run);
    bool DelegatedReadOnly(string run);
    List<AnsweredQuestion> Answered(string run);
    string CheckpointKey(string run, string activity);
}

internal interface IToolOperationsProjection
{
    object ArtifactPage(string run, string id, long offset, int limit);
    bool ScopeDenies(string run, string block, string key);
    bool HasProviderSnapshot(string run);
    bool SnapshotPermits(string run, string provider);
    bool ProviderSnapshotCurrent(string run);
}

internal interface IMemoryRecallIndexProjection
{
    List<LinkReview> RecentReviews(LinkTurn newer, LinkTurn older, List<LinkTurn> turns);
    List<LinkReview> ReadReviews(
        LinkTurn newer,
        LinkTurn older,
        Func<string, bool> visible,
        long before,
        int limit);
    Candidate[] RankedEvidence(string query, DocumentMatches matches, int limit);
}

internal interface IProcedureAuthorityProjection
{
    Grant? AuthorityFor(string run);
    string? ApprovedGrant(string run, string id, bool create);
    object? Offer(GrantScope scope);
    bool ProcedureCommitted(string run);
}

internal interface IPublicationPolicyProjection
{
    object ComparePublication(JsonElement data);
}

internal interface IWorkflowCallsProjection
{
    bool InvocationPolicyCurrent(string run);
    long TreeToolAdmissions(string run);
    Initiator? FindInitiator(string run);
}
