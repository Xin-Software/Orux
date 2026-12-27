namespace Orux.Application.Persistence;

/// <summary>Reads discovery projections.</summary>
public interface IDiscoveryReader
{
    /// <summary>Returns opportunities for opportunity cues.</summary>
    List<OpportunityCuesOpportunitiesProjection> OpportunitiesOpportunityCues();
    /// <summary>Reads discovery config data for agent intake.</summary>
    object? ReadAgentIntake();
    /// <summary>Reads discovery config data for check discovery budget.</summary>
    object? ReadCheckDiscoveryBudget(string root);
    /// <summary>Reads discovery config data for discovery revision.</summary>
    BrainRevision? ReadDiscoveryRevision();
    /// <summary>Reads discovery config data for discovery status.</summary>
    object? ReadDiscoveryStatus();
    /// <summary>Reads discovery config data for discovery status paused.</summary>
    object? ReadDiscoveryStatusPaused();
    /// <summary>Reads discovery config data for next discovery.</summary>
    object? ReadHourlyLimit();
    /// <summary>Reads discovery config data for offer reduction.</summary>
    long? ReadOfferReduction();
    /// <summary>Reads discovery config data for save discovery.</summary>
    long? ReadSaveDiscovery();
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
    object? GetIdByParent(string item);
    /// <summary>Gets interest by identifier.</summary>
    object? GetInterestById(string id);
    /// <summary>Gets step by identifier.</summary>
    object? GetStepById(string id);
    /// <summary>Returns investigation costs for discovery items.</summary>
    List<InvestigationCostsProjection> InvestigationCosts();
    /// <summary>Returns link turns for discovery items.</summary>
    List<DiscoveryItemsLinkTurnsProjection> LinkTurns(string? runId);
    /// <summary>Returns opportunities for discovery items.</summary>
    List<DiscoveryItemsOpportunitiesProjection> OpportunitiesDiscoveryItems();
    /// <summary>Reads discovery items data for check tangent.</summary>
    long? ReadCheckTangent(string origin, string parent, string text);
    /// <summary>Reads discovery items data for current objective.</summary>
    object? ReadCurrentObjective(string? runId);
    /// <summary>Reads discovery items data for discovery origin.</summary>
    object? ReadDiscoveryOrigin(string id);
    /// <summary>Reads discovery items data for eligible opportunity.</summary>
    long? ReadEligibleOpportunity(string id);
    /// <summary>Reads discovery items data for eligible opportunity identifier.</summary>
    object? ReadEligibleOpportunityId(bool allowReview, bool allowPrediction);
    /// <summary>Reads discovery items data for evidence run.</summary>
    object? ReadEvidenceRun(string? runId, string id);
    /// <summary>Reads discovery items data for experiment reference.</summary>
    object? ReadExperimentReference(string? runId);
    /// <summary>Reads discovery items data for finish manual experiment.</summary>
    object? ReadFinishManualExperiment(string first, string late);
    /// <summary>Reads discovery items data for next discovery.</summary>
    object? NextDiscoveryItem();
    /// <summary>Reads discovery items data for offer discovery.</summary>
    object? ReadOfferDiscovery(
        string origin,
        string reason,
        string reference,
        long revision);
    /// <summary>Reads discovery items data for offer discovery state.</summary>
    long? ReadOfferDiscoveryState();
    /// <summary>Reads discovery items data for origin profile.</summary>
    object? ReadOriginProfile(string run);
    /// <summary>Reads discovery items data for pending investigation.</summary>
    long? ReadPendingInvestigation(string origin);
    /// <summary>Reads discovery items data for queue episode.</summary>
    object? ReadQueueEpisode(string origin);
    /// <summary>Reads discovery items data for reconcile discovery.</summary>
    object? ReadReconcileDiscovery(string runId);
    /// <summary>Reads discovery items data for release discovery.</summary>
    object? ReadReleaseDiscovery(string id);
    /// <summary>Reads discovery items data for request interest.</summary>
    object? ReadRequestInterest(string parent, string? runId);
    /// <summary>Reads discovery items data for resource pressure.</summary>
    object? ReadResourcePressure();
    /// <summary>Returns prior opportunities for discovery cues.</summary>
    List<PriorOpportunitiesProjection> PriorOpportunities(string id);
    /// <summary>Returns discovery view for discovery members.</summary>
    List<DiscoveryMembersDiscoveryViewProjection> DiscoveryViewDiscoveryMembers(
        string sourceId,
        string origin);
    /// <summary>Checks for matching event records in discovery members.</summary>
    long? HasEvent(string origin);
    /// <summary>Reads discovery members data for discovery member.</summary>
    long? ReadDiscoveryMember(string item, string eventId);
    /// <summary>Returns discovery signals for discovery signals.</summary>
    List<DiscoverySignalsProjection> DiscoverySignals();
    /// <summary>Checks for matching item records in discovery signals.</summary>
    long? HasItem(string item);
}

/// <summary>Persists discovery changes in the command transaction.</summary>
public interface IDiscoveryStore : IDiscoveryReader
{
    /// <summary>Inserts opportunity cues data for record opportunity.</summary>
    int InsertRecordOpportunity(string origin);
    /// <summary>Inserts opportunity cues data for record opportunity origin.</summary>
    int InsertRecordOpportunityOrigin(string origin);
    /// <summary>Inserts opportunity cues data for record review cue.</summary>
    int InsertRecordReviewCue(string origin, string reason);
    /// <summary>Updates opportunity cues data for opportunities.</summary>
    int UpdateOpportunities(string? runId, string origin);
    /// <summary>Updates opportunity cues data for record opportunity.</summary>
    int UpdateRecordOpportunity(string eventId);
    /// <summary>Updates discovery config data for available session.</summary>
    int UpdateAvailableSession(string revision);
    /// <summary>Updates discovery config data for configure discovery.</summary>
    int UpdateConfigureDiscovery(long hourly);
    /// <summary>Updates discovery config data for configure discovery hourly.</summary>
    int UpdateConfigureDiscoveryHourly();
    /// <summary>Updates discovery config data for configure discovery intake.</summary>
    int UpdateConfigureDiscoveryIntake(string action);
    /// <summary>Updates discovery config data for configure discovery paused.</summary>
    int UpdateConfigureDiscoveryPaused(int paused);
    /// <summary>Updates discovery config data for offer discovery.</summary>
    int UpdateOfferDiscovery();
    /// <summary>Inserts discovery items data for offer discovery.</summary>
    int InsertOfferDiscovery(
        string id,
        string origin,
        string reason,
        string reference,
        long revision,
        string? parent,
        string? interest,
        long created,
        string state);
    /// <summary>Updates discovery items data for claim discovery.</summary>
    int UpdateClaimDiscovery(string run, string id);
    /// <summary>Updates discovery items data for complete discovery.</summary>
    int UpdateCompleteDiscovery(
        string run,
        string state,
        string? detail,
        long? wake,
        long retryAt);
    /// <summary>Updates discovery items data for control discovery.</summary>
    int UpdateControlDiscovery(string? id);
    /// <summary>Updates discovery items data for control discovery state.</summary>
    int UpdateControlDiscoveryState(string? id);
    /// <summary>Updates discovery items data for eligible opportunity.</summary>
    int UpdateEligibleOpportunity(string id);
    /// <summary>Updates discovery items data for fail discovery.</summary>
    int UpdateFailDiscovery(string id, string reason);
    /// <summary>Updates discovery items data for finish manual experiment.</summary>
    int UpdateFinishManualExperiment(
        string first,
        string late,
        string closed,
        string id);
    /// <summary>Updates discovery items data for request interest.</summary>
    int UpdateRequestInterest(string id, string parent);
    /// <summary>Inserts discovery cues data for attach opportunities.</summary>
    int InsertAttachOpportunities(string item, string run);
    /// <summary>Inserts discovery members data for queue episode.</summary>
    int InsertQueueEpisode(string eventArg, string item);
    /// <summary>Inserts discovery presented data for discovery signals.</summary>
    int InsertDiscoverySignals(string? run, string item);
    /// <summary>Inserts discovery signals data for signal.</summary>
    int InsertSignal(
        string item,
        string document,
        long revision,
        string relevance);
    /// <summary>Updates discovery signals data for offer experience.</summary>
    int UpdateOfferExperience(string eventId, string? runId);

    /// <summary>Stores the pinned revision with its intake policy.</summary>
    int Save(BrainRevision revision, DiscoveryPolicy policy);
}
