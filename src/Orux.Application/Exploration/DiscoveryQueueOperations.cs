using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Learning.PersonalLearning;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryQueue(
    IConversationReader conversationData,
    IDiscoveryStore discoveryData,
    IDispatchReader dispatchData,
    IPromiseReader promiseData,
    Catalog Catalog,
    ConversationBlocks Conversation,
    IBrainReader inbox,
    IGraphStore graph)
{
    // The settlement transaction owns delivery. Terminal rows retain deduplication keys.
    internal string? OfferDiscovery(Opportunity work)
    {
        if (work.Reason != "prediction"
            && !discoveryData.IsConfigured())
            return null;
        // Store the original deduplication key even when all dispatch slots are occupied.
        bool full = discoveryData.HasActiveWork();
        string state = full ? "backlog" : "pending";
        string id = Guid.NewGuid().ToString("N");
        int added = discoveryData.Offer(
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
            discoveryData.CountOverflow();
        return discoveryData.ReadOfferDiscovery(
                   work.Origin,
                   work.Reason,
                   work.Reference,
                   work.Revision);
    }

    internal bool AgentIntake() =>
        discoveryData.LoadPolicy()?.Intake is "agent";

    internal void OfferFinding(BrainReceipt item, StoredDocument document)
    {
        if (document.Name == FindingType && IsOperatorEvent(item.EventId) && !AgentIntake())
            OfferDiscovery(new(item.EventId, "finding", document.Id, document.Revision));
    }

    // The inbox settlement trigger activates root interests before we offer the block.
    private bool PendingInvestigation(string origin) =>
        discoveryData.HasPendingInvestigation(origin);

    internal void OfferExperience(
        BrainReceipt item,
        BrainDisposition disposition,
        BrainSettings? settings = null)
    {
        if (disposition.State != "handled")
            return;
        Capture(item, settings);
        if (!discoveryData.IsConfigured())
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
        else if (ExperienceWindows.Frequency is > 0 and var size)
        {
            if (settings is { HistoryLimit: > 0, RecallLimit: > 0 })
                SealWindow(size);
        }
        else if (Conversation.ClosedBlock(item.EventId))
        {
            if (!PendingInvestigation(item.EventId))
                OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        }
        else if (ReviewRelationship(item.EventId))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        else if (conversationData.HasEventFocusEpisodes(item.EventId))
            QueueEpisode(item.EventId);
        else if (HasCommand(item))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        discoveryData.MarkSignalsSeen(item.EventId, item.RunId);
    }

    private void Capture(BrainReceipt item, BrainSettings? settings)
    {
        if (!Unified || !IsOperatorEvent(item.EventId))
            return;
        if (settings is not { HistoryLimit: > 0, RecallLimit: > 0 })
            return;
        if (discoveryData.ExperienceSequence(item.EventId) is long sequence)
            GraphDirectory.Capture(
                graph,
                conversationData,
                sequence,
                item.RunId!,
                Navigation && inbox.GetRememberByEvent(item.EventId) == 1);
        graph.Collect(DiscoveryTime);
    }

    // Membership is the durable intake cursor. The same transaction admits the work.
    internal void SealWindow(int size, bool partial = false)
    {
        List<ExperienceProjection> rows = discoveryData.WindowMembers(null, size);
        if (rows.Count == 0 || (!partial && rows.Count < size))
            return;
        string members = JsonSerializer.Serialize(rows.Select(r => r.Seq));
        OfferDiscovery(new(
            rows[^1].Event,
            "experience",
            ExperienceWindows.Prefix + members,
            rows[^1].Seq));
    }

    internal string ResolveSource(string address)
    {
        if (address.StartsWith("event:", StringComparison.Ordinal))
            return address.Length > 6 ? address[6..] : throw new ApiError(422, "invalid_address");
        if (!address.StartsWith("experience:", StringComparison.Ordinal))
            return address;
        if (!long.TryParse(address.AsSpan(11), out long seq) || seq <= 0)
            throw new ApiError(422, "invalid_address");
        return discoveryData.ExperienceEvent(seq)
            ?? throw new ApiError(403, "evidence_unavailable");
    }

    internal bool Delivered(string? run, string eventId) =>
        Maintenance && discoveryData.DeliveredExperience(run, eventId);

    internal string[] WindowSources(string item) =>
        discoveryData.WindowMembers(item, ExperienceWindows.MaximumTurns)
            .Select(row => row.Event).ToArray();

    // Preserve the operational receipt without inventing a subject or retaining the dialogue.
    private bool HasCommand(BrainReceipt item, bool failedOnly = false) =>
        dispatchData.HasCommand(item.RunId, failedOnly);

    // Combine up to four ordinary turns before admission. Never append to a claimed page.
    private void QueueEpisode(string origin)
    {
        if (discoveryData.HasEvent(origin))
            return;
        string? id =
            discoveryData.ReadQueueEpisode(origin)
                ?? OfferDiscovery(new(origin, "experience"));
        if (id != null)
            discoveryData.QueueEpisode(origin, id);
    }

    internal bool DiscoveryMember(string item, string eventId) =>
        discoveryData.IsMember(item, eventId);

    internal void OfferReview(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.Evaluation != "contradicted" && disposition.Reason != "improvement"
            && !Reconsidering(item.EventId))
            return;
        if (promiseData.ReadOfferReview(ReviewId(item.EventId)) is string origin)
        {
            if (AgentIntake())
                RecordReviewCue(origin, item);
            else
                OfferDiscovery(new(origin, "observation", item.EventId));
        }
    }

    internal void OfferReduction(string id)
    {
        if (AgentIntake() || ExperienceWindows.Frequency > 0)
            return;
        if (!discoveryData.IsConfigured())
            return;
        if (conversationData.ReadOfferReduction(id) is string origin)
            QueueEpisode(origin);
    }

    internal string? DiscoveryOrigin(string eventId) =>
        discoveryData.ReadDiscoveryOrigin(
                                DiscoveryItem(eventId));
    private bool ReviewRelationship(string origin) =>
        conversationData.HasReviewedLink(origin) && DiscoveryRevision()
            is { } revision
            && Catalog.DesignFor(revision.Version)?.Rows.Any(
                row => row.Kind == "Agent records"
                    && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                    && method.GetString() == "discoveryGraph") == true;
    internal BrainRevision? DiscoveryRevision() =>
        discoveryData.ReadDiscoveryRevision();

    private void RecordOpportunity(BrainReceipt item)
    {
        if (Conversation.ClosedBlock(item.EventId))
            discoveryData.LinkOrigin(item.EventId);
        if (HasCommand(item, failedOnly: true))
            discoveryData.RecordOpportunity(item.EventId);
        discoveryData.MarkSeen(item.EventId);
    }

    private void RecordReviewCue(string origin, BrainReceipt item) =>
        discoveryData.RecordReviewCue(
                                origin,
                                item.EventId);
}
