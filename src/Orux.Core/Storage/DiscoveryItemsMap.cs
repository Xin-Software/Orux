namespace Orux.Core.Storage;

/// <summary>Defines storage operations for discovery items.</summary>
public abstract class DiscoveryItemsMap
{
    /// <summary>Projects discovery block data from discovery items.</summary>
    public sealed class DiscoveryBlockRow
    {
        /// <summary>Gets the route.</summary>
        public string? Route { get; init; }
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the position.</summary>
        public long Position { get; init; }
    }

    /// <summary>Projects assessments data from discovery items.</summary>
    public sealed class AssessmentsRow
    {
        /// <summary>Gets the priority.</summary>
        public string? Priority { get; init; }
        /// <summary>Gets the decision.</summary>
        public string? Decision { get; init; }
        /// <summary>Gets the topic.</summary>
        public string Topic { get; init; } = null!;
        /// <summary>Gets the motivation.</summary>
        public string Motivation { get; init; } = null!;
        /// <summary>Gets the origins.</summary>
        public int Origins { get; init; }
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
    }

    /// <summary>Projects discovery view data from discovery items.</summary>
    public sealed class DiscoveryViewRow
    {
        /// <summary>Gets the subject.</summary>
        public string? Subject { get; init; }
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the interest.</summary>
        public string? Interest { get; init; }
        /// <summary>Gets the message.</summary>
        public string? Message { get; init; }
        /// <summary>Gets the reply.</summary>
        public string? Reply { get; init; }
        /// <summary>Gets the run.</summary>
        public string? Run { get; init; }
        /// <summary>Gets the previous.</summary>
        public string? Previous { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
        /// <summary>Gets the reason.</summary>
        public string Reason { get; init; } = null!;
        /// <summary>Gets the reference.</summary>
        public string Reference { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
    }

    /// <summary>Projects link turns data from discovery items.</summary>
    public sealed class LinkTurnsRow
    {
        /// <summary>Gets the route.</summary>
        public string? Route { get; init; }
        /// <summary>Gets the thread.</summary>
        public string Thread { get; init; } = null!;
        /// <summary>Gets the sequence number.</summary>
        public long Seq { get; init; }
        /// <summary>Gets the message.</summary>
        public string Message { get; init; } = null!;
    }

    /// <summary>Projects discovery status data from discovery items.</summary>
    public sealed class DiscoveryStatusRow
    {
        /// <summary>Gets the subject.</summary>
        public string? Subject { get; init; }
        /// <summary>Gets the reference.</summary>
        public string? Reference { get; init; }
        /// <summary>Gets the parent.</summary>
        public string? Parent { get; init; }
        /// <summary>Gets the run.</summary>
        public string? Run { get; init; }
        /// <summary>Gets the detail.</summary>
        public string? Detail { get; init; }
        /// <summary>Gets the priority.</summary>
        public string? Priority { get; init; }
        /// <summary>Gets the opportunity.</summary>
        public string? Opportunity { get; init; }
        /// <summary>Gets the decision.</summary>
        public string? Decision { get; init; }
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the origin.</summary>
        public string Origin { get; init; } = null!;
        /// <summary>Gets the reason.</summary>
        public string Reason { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the attempts.</summary>
        public int Attempts { get; init; }
        /// <summary>Gets the created.</summary>
        public long Created { get; init; }
        /// <summary>Gets the due.</summary>
        public long Due { get; init; }
        /// <summary>Gets the step.</summary>
        public int Step { get; init; }
        /// <summary>Gets the failures.</summary>
        public int Failures { get; init; }
    }

    /// <summary>Projects investigation costs data from discovery items.</summary>
    public sealed class InvestigationCostsRow
    {
        /// <summary>Gets the topic.</summary>
        public string Topic { get; init; } = null!;
        /// <summary>Gets the tokens.</summary>
        public long Tokens { get; init; }
        /// <summary>Gets the unsettled.</summary>
        public long Unsettled { get; init; }
        /// <summary>Gets the input tokens.</summary>
        public long InputTokens { get; init; }
        /// <summary>Gets the output tokens.</summary>
        public long OutputTokens { get; init; }
    }

    /// <summary>Projects opportunities data from discovery items.</summary>
    public sealed class OpportunitiesRow
    {
        /// <summary>Gets the key.</summary>
        public string Key { get; init; } = null!;
        /// <summary>Gets the reply.</summary>
        public string Reply { get; init; } = null!;
    }

    /// <summary>Returns assessments for discovery items.</summary>
    public abstract List<AssessmentsRow> Assessments(string query);
    /// <summary>Returns discovery block for discovery items.</summary>
    public abstract List<DiscoveryBlockRow> DiscoveryBlock(
        string? runId,
        int blockSize);
    /// <summary>Returns discovery status for discovery items.</summary>
    public abstract List<DiscoveryStatusRow> DiscoveryStatus(long offset);
    /// <summary>Returns discovery view for discovery items.</summary>
    public abstract List<DiscoveryViewRow> DiscoveryView(string? runId);
    /// <summary>Gets id by parent.</summary>
    public abstract object? GetIdByParent(string item);
    /// <summary>Gets interest by identifier.</summary>
    public abstract object? GetInterestById(string id);
    /// <summary>Gets step by identifier.</summary>
    public abstract object? GetStepById(string id);
    /// <summary>Returns investigation costs for discovery items.</summary>
    public abstract List<InvestigationCostsRow> InvestigationCosts();
    /// <summary>Returns link turns for discovery items.</summary>
    public abstract List<LinkTurnsRow> LinkTurns(string? runId);
    /// <summary>Returns opportunities for discovery items.</summary>
    public abstract List<OpportunitiesRow> Opportunities();
    /// <summary>Reads discovery items data for check tangent.</summary>
    public abstract long? ReadCheckTangent(string origin, string parent, string text);
    /// <summary>Reads discovery items data for current objective.</summary>
    public abstract object? ReadCurrentObjective(string? runId);
    /// <summary>Reads discovery items data for discovery origin.</summary>
    public abstract object? ReadDiscoveryOrigin(string id);
    /// <summary>Reads discovery items data for eligible opportunity.</summary>
    public abstract long? ReadEligibleOpportunity(string id);
    /// <summary>Reads discovery items data for eligible opportunity identifier.</summary>
    public abstract object? ReadEligibleOpportunityId(bool allowReview, bool allowPrediction);
    /// <summary>Reads discovery items data for evidence run.</summary>
    public abstract object? ReadEvidenceRun(string? runId, string id);
    /// <summary>Reads discovery items data for experiment reference.</summary>
    public abstract object? ReadExperimentReference(string? runId);
    /// <summary>Reads discovery items data for finish manual experiment.</summary>
    public abstract object? ReadFinishManualExperiment(string first, string late);
    /// <summary>Reads discovery items data for next discovery.</summary>
    public abstract object? ReadNextDiscovery();
    /// <summary>Reads discovery items data for offer discovery.</summary>
    public abstract object? ReadOfferDiscovery(
        string origin,
        string reason,
        string reference,
        long revision);
    /// <summary>Reads discovery items data for offer discovery state.</summary>
    public abstract long? ReadOfferDiscoveryState();
    /// <summary>Reads discovery items data for origin profile.</summary>
    public abstract object? ReadOriginProfile(string run);
    /// <summary>Reads discovery items data for pending investigation.</summary>
    public abstract long? ReadPendingInvestigation(string origin);
    /// <summary>Reads discovery items data for queue episode.</summary>
    public abstract object? ReadQueueEpisode(string origin);
    /// <summary>Reads discovery items data for reconcile discovery.</summary>
    public abstract object? ReadReconcileDiscovery(string runId);
    /// <summary>Reads discovery items data for release discovery.</summary>
    public abstract object? ReadReleaseDiscovery(string id);
    /// <summary>Reads discovery items data for request interest.</summary>
    public abstract object? ReadRequestInterest(string parent, string? runId);
    /// <summary>Reads discovery items data for resource pressure.</summary>
    public abstract object? ReadResourcePressure();
    /// <summary>Inserts discovery items data for offer discovery.</summary>
    public abstract int InsertOfferDiscovery(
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
    public abstract int UpdateClaimDiscovery(string run, string id);
    /// <summary>Updates discovery items data for complete discovery.</summary>
    public abstract int UpdateCompleteDiscovery(
        string run,
        string state,
        string? detail,
        long? wake,
        long retryAt);
    /// <summary>Updates discovery items data for control discovery.</summary>
    public abstract int UpdateControlDiscovery(string? id);
    /// <summary>Updates discovery items data for control discovery state.</summary>
    public abstract int UpdateControlDiscoveryState(string? id);
    /// <summary>Updates discovery items data for eligible opportunity.</summary>
    public abstract int UpdateEligibleOpportunity(string id);
    /// <summary>Updates discovery items data for fail discovery.</summary>
    public abstract int UpdateFailDiscovery(string id, string reason);
    /// <summary>Updates discovery items data for finish manual experiment.</summary>
    public abstract int UpdateFinishManualExperiment(
        string first,
        string late,
        string closed,
        string id);
    /// <summary>Updates discovery items data for request interest.</summary>
    public abstract int UpdateRequestInterest(string id, string parent);
}
