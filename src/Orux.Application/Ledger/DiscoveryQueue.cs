using Orux.Core;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.PersonalLearning;

namespace Orux.Application.Ledger;

/// <summary>Provides discovery cycle operations.</summary>
public sealed partial class DiscoveryCycle
{
    private const string DiscoveryPrefix = " discovery ";

    /// <summary>Checks whether the discovery cycle is discovery.</summary>
    public static bool IsDiscovery(string id) =>
        id.StartsWith(DiscoveryPrefix, StringComparison.Ordinal);

    private static long DiscoveryTime => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    internal sealed record Opportunity(
        string Origin,
        string Reason,
        string Reference = "",
        long Revision = 0,
        string? Parent = null,
        string? Interest = null);

    // The settlement transaction owns delivery. Terminal rows retain deduplication keys.
    internal string? OfferDiscovery(Opportunity work)
    {
        if (work.Reason != "prediction"
            && writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return null;
        // Store the original deduplication key even when all dispatch slots are occupied.
        bool full = writer.Discovery.DiscoveryItems.ReadOfferDiscoveryState() != null;
        string state = full ? "backlog" : "pending";
        string id = Guid.NewGuid().ToString("N");
        int added = writer.Discovery.DiscoveryItems.InsertOfferDiscovery(
                        id,
                        work.Origin,
                        work.Reason,
                        work.Reference,
                        work.Revision,
                        work.Parent,
                        work.Interest,
                        DiscoveryTime,
                        work.Reason == "interest" ? "staged" : state);
        if (added != 0 && full)
            writer.Discovery.DiscoveryConfig.UpdateOfferDiscovery();
        return writer.Discovery.DiscoveryItems.ReadOfferDiscovery(
                   work.Origin,
                   work.Reason,
                   work.Reference,
                   work.Revision) as string;
    }

    internal bool AgentIntake() =>
        writer.Discovery.DiscoveryConfig.ReadAgentIntake() is "agent";

    internal void OfferFinding(BrainReceipt item, StoredDocument document)
    {
        if (document.Name == FindingType && IsOperatorEvent(item.EventId) && !AgentIntake())
            OfferDiscovery(new(item.EventId, "finding", document.Id, document.Revision));
    }

    // The inbox settlement trigger activates root interests before we offer the block.
    private bool PendingInvestigation(string origin) =>
        writer.Discovery.DiscoveryItems.ReadPendingInvestigation(origin) != null;

    internal void OfferExperience(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.State != "handled"
            || writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return;
        if (IsReview(item.EventId))
        {
            OfferReview(item, disposition);
            return;
        }
        if (!IsOperatorEvent(item.EventId))
            return;
        if (AgentIntake())
            RecordOpportunity(item);
        else if (Conversation.ClosedBlock(item.EventId))
        {
            if (!PendingInvestigation(item.EventId))
                OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        }
        else if (ReviewRelationship(item.EventId))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        else if (writer.Conversation.FocusEpisodes.HasEvent(item.EventId) != null)
            QueueEpisode(item.EventId);
        else if (HasCommand(item))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        writer.Discovery.DiscoverySignals.UpdateOfferExperience(item.EventId, item.RunId);
    }

    // Preserve the operational receipt without inventing a subject or retaining the dialogue.
    private bool HasCommand(BrainReceipt item, bool failedOnly = false) =>
        writer.Dispatch.LocalCalls.ReadHasCommand(item.RunId, failedOnly) != null;

    // Combine up to four ordinary turns before admission. Never append to a claimed page.
    private void QueueEpisode(string origin)
    {
        if (writer.Discovery.DiscoveryMembers.HasEvent(origin) != null)
            return;
        string? id =
            writer.Discovery.DiscoveryItems.ReadQueueEpisode(origin) as string
                ?? OfferDiscovery(new(origin, "experience"));
        if (id != null)
            writer.Discovery.DiscoveryMembers.InsertQueueEpisode(origin, id);
    }

    internal bool DiscoveryMember(string item, string eventId) =>
        writer.Discovery.DiscoveryMembers.ReadDiscoveryMember(item, eventId) != null;

    internal void OfferReview(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.Evaluation != "contradicted" && disposition.Reason != "improvement"
            && !Reconsidering(item.EventId))
            return;
        if (writer.Promise.BrainPromises.ReadOfferReview(ReviewId(item.EventId)) is string origin)
        {
            if (AgentIntake())
                RecordReviewCue(origin, item);
            else
                OfferDiscovery(new(origin, "observation", item.EventId));
        }
    }

    internal void OfferReduction(string id)
    {
        if (AgentIntake())
            return;
        if (writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return;
        if (writer.Conversation.FocusEpisodes.ReadOfferReduction(id) is string origin)
            QueueEpisode(origin);
    }

    internal string? DiscoveryOrigin(string eventId) =>
        writer.Discovery.DiscoveryItems.ReadDiscoveryOrigin(
                                DiscoveryItem(eventId)) as string;
}
