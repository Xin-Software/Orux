namespace Orux.Core.Storage;

internal abstract class DiscoveryItemsMap
{
    internal sealed class DiscoveryBlockRow
    {
        internal string? Route { get; init; }
        internal string Thread { get; init; } = null!;
        internal long Position { get; init; }
    }

    internal sealed class AssessmentsRow
    {
        internal string? Priority { get; init; }
        internal string? Decision { get; init; }
        internal string Topic { get; init; } = null!;
        internal string Motivation { get; init; } = null!;
        internal int Origins { get; init; }
        internal string Origin { get; init; } = null!;
    }

    internal sealed class DiscoveryViewRow
    {
        internal string? Subject { get; init; }
        internal string? Parent { get; init; }
        internal string? Interest { get; init; }
        internal string? Message { get; init; }
        internal string? Reply { get; init; }
        internal string? Run { get; init; }
        internal string? Previous { get; init; }
        internal string Id { get; init; } = null!;
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
        internal string Reference { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal sealed class LinkTurnsRow
    {
        internal string? Route { get; init; }
        internal string Thread { get; init; } = null!;
        internal long Seq { get; init; }
        internal string Message { get; init; } = null!;
    }

    internal sealed class DiscoveryStatusRow
    {
        internal string? Subject { get; init; }
        internal string? Reference { get; init; }
        internal string? Parent { get; init; }
        internal string? Run { get; init; }
        internal string? Detail { get; init; }
        internal string? Priority { get; init; }
        internal string? Opportunity { get; init; }
        internal string? Decision { get; init; }
        internal string Id { get; init; } = null!;
        internal string Origin { get; init; } = null!;
        internal string Reason { get; init; } = null!;
        internal long Revision { get; init; }
        internal string State { get; init; } = null!;
        internal int Attempts { get; init; }
        internal long Created { get; init; }
        internal long Due { get; init; }
        internal int Step { get; init; }
        internal int Failures { get; init; }
    }

    internal sealed class InvestigationCostsRow
    {
        internal string Topic { get; init; } = null!;
        internal long Tokens { get; init; }
        internal long Unsettled { get; init; }
        internal long InputTokens { get; init; }
        internal long OutputTokens { get; init; }
    }

    internal sealed class OpportunitiesRow
    {
        internal string Key { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal abstract List<AssessmentsRow> Assessments(string query);
    internal abstract List<DiscoveryBlockRow> DiscoveryBlock(
        string? runId,
        int blockSize);
    internal abstract List<DiscoveryStatusRow> DiscoveryStatus(long offset);
    internal abstract List<DiscoveryViewRow> DiscoveryView(string? runId);
    internal abstract object? GetIdByParent(string item);
    internal abstract object? GetInterestById(string id);
    internal abstract object? GetStepById(string id);
    internal abstract List<InvestigationCostsRow> InvestigationCosts();
    internal abstract List<LinkTurnsRow> LinkTurns(string? runId);
    internal abstract List<OpportunitiesRow> Opportunities();
    internal abstract long? ReadCheckTangent(string origin, string parent, string text);
    internal abstract object? ReadCurrentObjective(string? runId);
    internal abstract object? ReadDiscoveryOrigin(string id);
    internal abstract long? ReadEligibleOpportunity(string id);
    internal abstract object? ReadEligibleOpportunityId(bool allowReview, bool allowPrediction);
    internal abstract object? ReadEvidenceRun(string? runId, string id);
    internal abstract object? ReadExperimentReference(string? runId);
    internal abstract object? ReadFinishManualExperiment(string first, string late);
    internal abstract object? ReadNextDiscovery();
    internal abstract object? ReadOfferDiscovery(
        string origin,
        string reason,
        string reference,
        long revision);
    internal abstract long? ReadOfferDiscoveryState();
    internal abstract object? ReadOriginProfile(string run);
    internal abstract long? ReadPendingInvestigation(string origin);
    internal abstract object? ReadQueueEpisode(string origin);
    internal abstract object? ReadReconcileDiscovery(string runId);
    internal abstract object? ReadReleaseDiscovery(string id);
    internal abstract object? ReadRequestInterest(string parent, string? runId);
    internal abstract object? ReadResourcePressure();
    internal abstract int InsertOfferDiscovery(
        string id,
        string origin,
        string reason,
        string reference,
        long revision,
        string? parent,
        string? interest,
        long created,
        string state);
    internal abstract int UpdateClaimDiscovery(string run, string id);
    internal abstract int UpdateCompleteDiscovery(
        string run,
        string state,
        string? detail,
        long? wake,
        long retryAt);
    internal abstract int UpdateControlDiscovery(string? id);
    internal abstract int UpdateControlDiscoveryState(string? id);
    internal abstract int UpdateEligibleOpportunity(string id);
    internal abstract int UpdateFailDiscovery(string id, string reason);
    internal abstract int UpdateFinishManualExperiment(
        string first,
        string late,
        string closed,
        string id);
    internal abstract int UpdateRequestInterest(string id, string parent);
}
