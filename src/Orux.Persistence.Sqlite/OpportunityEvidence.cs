using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainOperations;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCommands
{
    private sealed record OpportunityCue(
        string Origin,
        string Reason,
        string? Review,
        string? Subject);

    private void RecordOpportunity(BrainReceipt item)
    {
        if (Conversation.ClosedBlock(item.EventId))
            writer.Discovery.OpportunityCues.InsertRecordOpportunityOrigin(item.EventId);
        if (HasCommand(item, failedOnly: true))
            writer.Discovery.OpportunityCues.InsertRecordOpportunity(item.EventId);
        writer.Discovery.OpportunityCues.UpdateRecordOpportunity(item.EventId);
    }

    private void RecordReviewCue(string origin, BrainReceipt item) =>
        writer.Discovery.OpportunityCues.InsertRecordReviewCue(
                                origin,
                                item.EventId);

    // The current event owns admission and spending. Earlier cues supply context only.
    // Never grant access to an older transcript or tool invocation through a cue.
    private void AttachOpportunities(string id, string run) =>
        writer.Discovery.DiscoveryCues.InsertAttachOpportunities(id, run);

    private object PriorOpportunities(string id) =>
        writer.Discovery.DiscoveryCues.PriorOpportunities(id)
            .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus))
                .ToList().Select(CueEvidence).ToArray();

    private object CueEvidence(OpportunityCue cue) => new
    {
        cue.Origin,
        cue.Subject,
        cue.Reason,
        cue.Review,
        effort = Effort.ExperienceEffort(cue.Origin),
    };

    internal object? Opportunities(BrainReceipt item) => writer.Write<object?>(
        () =>
        {
            if (!AgentIntake() || !IsOperatorEvent(item.EventId) || !Effort.CanCompareEffort(item))
                return null;
            List<OpportunityCue> cues =
                writer.Discovery.OpportunityCues.Opportunities()
                    .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus)).ToList();
            foreach (OpportunityCue cue in cues)
                writer.Discovery.OpportunityCues.UpdateOpportunities(item.RunId, cue.Origin);
            return new
            {
                intake = "agent",
                pending = cues.Select(CueEvidence).ToArray(),
                recentInvestigations = InvestigationCosts(),
                deferred =
                    writer.Discovery.DiscoveryItems.Opportunities()
                        .Select(r => new { opportunity = r.Key, motivation = r.Reply }).ToList(),
            };
        });

    internal object InvestigationCosts() =>
        writer.Discovery.DiscoveryItems.InvestigationCosts().Select(r => new
        {
            topic = r.Topic,
            tokens = r.Tokens,
            unsettled = r.Unsettled,
            inputTokens = r.InputTokens,
            outputTokens = r.OutputTokens,
        }).ToList();

    private static void AssessInterest(JsonObject request)
    {
        string decision = (string?)request["decision"] ?? "discover";
        if (decision is not ("discover" or "defer" or "dismiss" or "resolve")
            || (long?)request["estimateTokens"] is < 0
            || (long?)request["investmentTokens"] is < 0)
            throw new ApiError(422, "invalid_assessment");
        if (decision != "discover")
            request["priority"] = "dormant";
    }
}
