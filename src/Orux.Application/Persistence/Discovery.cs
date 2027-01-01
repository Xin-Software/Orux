namespace Orux.Application.Persistence;

/// <summary>Reads discovery projections.</summary>
public interface IDiscoveryReader
{
    /// <summary>Returns the last sequence visible to an active maintenance run.</summary>
    long? WindowBoundary(string? run);
    /// <summary>Checks delivery and the current eligibility of an older exchange.</summary>
    bool DeliveredExperience(string? run, string eventId);
    /// <summary>Checks whether the oldest unclaimed experience has aged enough.</summary>
    bool WindowDue(long cutoff);
    /// <summary>Looks up an experience address without granting access.</summary>
    long? ExperienceSequence(string eventId);
    /// <summary>Resolves a sequence without granting evidence access.</summary>
    string? ExperienceEvent(long seq);
    /// <summary>Reads unclaimed experiences or the eligible members of a sealed window.</summary>
    List<ExperienceProjection> WindowMembers(string? item, int limit);
    /// <summary>Returns opportunities for opportunity cues.</summary>
    List<OpportunityCuesOpportunitiesProjection> OpportunitiesOpportunityCues();
    /// <summary>Loads the installed policy, if any.</summary>
    DiscoveryPolicy? LoadPolicy();
    /// <summary>Discovery limit.</summary>
    long? DiscoveryLimit(string root);
    /// <summary>Reads discovery config data for discovery revision.</summary>
    BrainRevision? ReadDiscoveryRevision();
    /// <summary>Overflow count.</summary>
    long? OverflowCount();
    /// <summary>Available hourly limit.</summary>
    long? AvailableHourlyLimit();
    /// <summary>Reads discovery config data for offer reduction.</summary>
    bool IsConfigured();
    /// <summary>Returns assessments for discovery items.</summary>
    List<AssessmentsProjection> Assessments(string query);
    /// <summary>Returns discovery block for discovery items.</summary>
    List<DiscoveryBlockProjection> DiscoveryBlock(
        string? runId,
        int blockSize);
    /// <summary>Returns discovery status for discovery items.</summary>
    List<DiscoveryStatusProjection> DiscoveryStatus(long offset);
    /// <summary>Returns discovery view for discovery items.</summary>
    List<DiscoveryItemsDiscoveryViewProjection> DiscoveryViewDiscoveryItems(string? runId);
    /// <summary>Gets id by parent.</summary>
    string? GetIdByParent(string item);
    /// <summary>Gets interest by identifier.</summary>
    string? GetInterestById(string id);
    /// <summary>Gets step by identifier.</summary>
    long GetStepById(string id);
    /// <summary>Returns investigation costs for discovery items.</summary>
    List<InvestigationCostsProjection> InvestigationCosts();
    /// <summary>Returns link turns for discovery items.</summary>
    List<DiscoveryItemsLinkTurnsProjection> LinkTurns(string? runId);
    /// <summary>Returns opportunities for discovery items.</summary>
    List<DiscoveryItemsOpportunitiesProjection> OpportunitiesDiscoveryItems();
    /// <summary>Reads discovery items data for check tangent.</summary>
    bool HasDuplicateTopic(string origin, string parent, string text);
    /// <summary>Reads discovery items data for current objective.</summary>
    string? ReadCurrentObjective(string? runId);
    /// <summary>Reads discovery items data for discovery origin.</summary>
    string? ReadDiscoveryOrigin(string id);
    /// <summary>Reads discovery items data for eligible opportunity.</summary>
    bool IsExpired(string id);
    /// <summary>Reads discovery items data for eligible opportunity identifier.</summary>
    string? ReadEligibleOpportunityId(bool allowReview, bool allowPrediction);
    /// <summary>Reads discovery items data for evidence run.</summary>
    string? ReadEvidenceRun(string? runId, string id);
    /// <summary>Reads discovery items data for experiment reference.</summary>
    string? ReadExperimentReference(string? runId);
    /// <summary>Reads discovery items data for finish manual experiment.</summary>
    string? ReadFinishManualExperiment(string first, string late);
    /// <summary>Reads discovery items data for next discovery.</summary>
    string? NextDiscoveryItem();
    /// <summary>Reads discovery items data for offer discovery.</summary>
    string? ReadOfferDiscovery(
        string origin,
        string reason,
        string reference,
        long revision);
    /// <summary>Reads discovery items data for offer discovery state.</summary>
    bool HasActiveWork();
    /// <summary>Reads discovery items data for origin profile.</summary>
    string? ReadOriginProfile(string run);
    /// <summary>Has pending investigation.</summary>
    bool HasPendingInvestigation(string origin);
    /// <summary>Reads discovery items data for queue episode.</summary>
    string? ReadQueueEpisode(string origin);
    /// <summary>Reads discovery items data for reconcile discovery.</summary>
    string? ReadReconcileDiscovery(string runId);
    /// <summary>Reads discovery items data for release discovery.</summary>
    string? ReadReleaseDiscovery(string id);
    /// <summary>Reads discovery items data for request interest.</summary>
    string? ReadRequestInterest(string parent, string? runId);
    /// <summary>Reads discovery items data for resource pressure.</summary>
    long ReadResourcePressure();
    /// <summary>Returns prior opportunities for discovery cues.</summary>
    List<PriorOpportunitiesProjection> PriorOpportunities(string id);
    /// <summary>Returns discovery view for discovery members.</summary>
    List<DiscoveryMembersDiscoveryViewProjection> DiscoveryViewDiscoveryMembers(
        string sourceId,
        string origin);
    /// <summary>Checks for matching event records in discovery members.</summary>
    bool HasEvent(string origin);
    /// <summary>Is member.</summary>
    bool IsMember(string item, string eventId);
    /// <summary>Returns discovery signals for discovery signals.</summary>
    List<DiscoverySignalsProjection> DiscoverySignals();
    /// <summary>Checks for matching item records in discovery signals.</summary>
    bool HasItem(string item);
}

/// <summary>Persists discovery changes in the command transaction.</summary>
public interface IDiscoveryStore : IDiscoveryReader
{
    /// <summary>Record opportunity.</summary>
    void RecordOpportunity(string origin);
    /// <summary>Link origin.</summary>
    void LinkOrigin(string origin);
    /// <summary>Record review cue.</summary>
    void RecordReviewCue(string origin, string reason);
    /// <summary>Mark presented.</summary>
    void MarkPresented(string? runId, string origin);
    /// <summary>Mark seen.</summary>
    void MarkSeen(string eventId);
    /// <summary>Pin revision.</summary>
    void PinRevision(string revision);
    /// <summary>Applies a policy to an existing installation.</summary>
    bool ChangePolicy(DiscoveryPolicy policy);
    /// <summary>Count overflow.</summary>
    void CountOverflow();
    /// <summary>Offer.</summary>
    int Offer(
        string id,
        string origin,
        string reason,
        string reference,
        long revision,
        string? parent,
        string? interest,
        long created,
        string state);
    /// <summary>Claims eligible work when no foreground work blocks it.</summary>
    bool TryClaim(string run, string id);
    /// <summary>Loads the item and any effects that prevent a retry.</summary>
    DiscoveryWork? Load(string id);
    /// <summary>Loads the item associated with a completed run.</summary>
    DiscoveryWork? ForRun(string run);
    /// <summary>Replaces the observed state if no other transition won.</summary>
    bool Save(DiscoveryWork original, DiscoveryWork next);
    /// <summary>Expire.</summary>
    int Expire(string id);
    /// <summary>Fail.</summary>
    int Fail(string id, string reason);
    /// <summary>Finish experiment.</summary>
    void FinishExperiment(
        string first,
        string late,
        string closed,
        string id);
    /// <summary>Request interest.</summary>
    void RequestInterest(string id, string parent);
    /// <summary>Attach opportunities.</summary>
    void AttachOpportunities(string item, string run);
    /// <summary>Queue episode.</summary>
    void QueueEpisode(string eventArg, string item);
    /// <summary>Record signals.</summary>
    void RecordSignals(string? run, string item);
    /// <summary>Signal.</summary>
    int Signal(
        string item,
        string document,
        long revision,
        string relevance);
    /// <summary>Mark signals seen.</summary>
    void MarkSignalsSeen(string eventId, string? runId);

    /// <summary>Stores the pinned revision with its intake policy.</summary>
    int Save(BrainRevision revision, DiscoveryPolicy policy);
}
