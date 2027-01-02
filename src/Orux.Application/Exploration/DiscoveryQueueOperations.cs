using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.Learning.PersonalLearning;

namespace Orux.Application.Exploration;

internal sealed class DiscoveryQueue(
    GraphWriter writer,
    IDiscoveryStore discoveryData,
    IPromiseReader promiseData,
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

    internal void OfferExperience(
        BrainReceipt item,
        BrainDisposition disposition)
    {
        if (disposition.State != "handled")
            return;
        Capture(item);
        if (!discoveryData.IsConfigured())
            return;
        if (IsReview(item.EventId))
        {
            OfferReview(item, disposition);
            return;
        }
        if (!IsOperatorEvent(item.EventId))
            return;
        if (!AgentIntake())
            SealWindow(ExperienceWindows.Frequency);
    }

    private void Capture(BrainReceipt item)
    {
        if (!IsOperatorEvent(item.EventId))
            return;
        if (discoveryData.ExperienceSequence(item.EventId) is long sequence)
            writer.Capture(
                sequence,
                item.RunId!,
                inbox.GetRememberByEvent(item.EventId) == 1);
        graph.Collect(DiscoveryTime);
    }

    // Membership is the durable intake cursor. The same transaction admits the work.
    private void SealWindow(int size)
    {
        List<ExperienceProjection> rows = discoveryData.WindowMembers(null, size);
        if (rows.Count < size)
            return;
        string members = JsonSerializer.Serialize(rows.Select(r => r.Seq));
        OfferDiscovery(new(
            rows[^1].Event,
            "experience",
            ExperienceWindows.Prefix + members,
            rows[^1].Seq));
    }

    internal bool Delivered(string? run, string eventId) =>
        discoveryData.DeliveredExperience(run, eventId);

    internal string[] WindowSources(string item) =>
        discoveryData.WindowMembers(item, ExperienceWindows.MaximumTurns)
            .Select(row => row.Event).ToArray();

    internal bool DiscoveryMember(string item, string eventId) =>
        discoveryData.IsMember(item, eventId);

    internal void OfferReview(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.Evaluation != "contradicted" && disposition.Reason != "improvement"
            && !Reconsidering(item.EventId))
            return;
        if (!AgentIntake() && promiseData.ReadOfferReview(ReviewId(item.EventId)) is string origin)
            OfferDiscovery(new(origin, "observation", item.EventId));
    }

    internal string? DiscoveryOrigin(string eventId) =>
        discoveryData.ReadDiscoveryOrigin(
                                DiscoveryItem(eventId));

    internal BrainRevision? DiscoveryRevision() =>
        discoveryData.ReadDiscoveryRevision();
}
