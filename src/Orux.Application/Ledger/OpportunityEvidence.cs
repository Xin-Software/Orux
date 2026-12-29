using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    internal sealed record OpportunityCue(
        string Origin,
        string Reason,
        string? Review,
        string? Subject);

    private void RecordOpportunity(BrainReceipt item)
    {
        if (Conversation.ClosedBlock(item.EventId))
            writer.Discovery.LinkOrigin(item.EventId);
        if (HasCommand(item, failedOnly: true))
            writer.Discovery.RecordOpportunity(item.EventId);
        writer.Discovery.MarkSeen(item.EventId);
    }

    private void RecordReviewCue(string origin, BrainReceipt item) =>
        writer.Discovery.RecordReviewCue(
                                origin,
                                item.EventId);

    // The current event owns admission and spending. Earlier cues supply context only.
    // Never grant access to an older transcript or tool invocation through a cue.
    internal void AttachOpportunities(string id, string run) =>
        writer.Discovery.AttachOpportunities(id, run);

    private object PriorOpportunities(string id) =>
        writer.Discovery.PriorOpportunities(id)
            .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus))
                .ToList().Select(CueEvidence).ToArray();

    internal object CueEvidence(OpportunityCue cue) => new
    {
        cue.Origin,
        cue.Subject,
        cue.Reason,
        cue.Review,
        effort = Effort.ExperienceEffort(cue.Origin),
    };

    internal object InvestigationCosts() =>
        writer.Discovery.InvestigationCosts().Select(r => new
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

    object IDiscoveryCycleProjection.InvestigationCosts() =>
        InvestigationCosts();
}
