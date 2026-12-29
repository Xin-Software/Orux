using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    private bool ReviewRelationship(string origin) =>
        writer.Conversation.HasReviewedLink(origin) && DiscoveryRevision()
            is { } revision
            && Catalog.DesignFor(revision.Version)?.Rows.Any(
                row => row.Kind == "Agent records"
                    && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                    && method.GetString() == "discoveryGraph") == true;

    internal sealed record LinkTurn(long Seq, string Event, string Message, string? Reply);

    // A background run can inspect only this slice of the originating operator route.
    internal List<LinkTurn> LinkTurns(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        int limit = Math.Min(8, writer.Brain.RequireBrain().Settings.HistoryLimit);
        var scope = writer.Discovery.LinkTurns(item.RunId).Select(r => new
        {
            Thread = r.Thread,
            Route = r.Route,
            Seq = r.Seq,
            Message = r.Message,
        }).SingleOrDefault();
        if (scope == null || limit < 2)
            return [];
        DialogueMatch? related = Attention.ActivateDialogue(
            scope.Thread,
            scope.Route,
            scope.Message,
            scope.Seq,
            limit - 1);
        List<LinkTurn> turns = writer.Conversation.LinkTurns(
                                scope.Thread,
                                scope.Route,
                                scope.Seq,
                                limit,
                                related?.Seq)
                                    .Select(r => new LinkTurn(r.Seq, r.Event, r.Message, r.Reply))
                                        .ToList();
        return turns.FirstOrDefault()?.Seq == scope.Seq ? turns : [];
    }

    internal List<Relationship> PairLinks(LinkTurn newer, LinkTurn older) =>
        writer.Relationship.PairLinks(newer.Seq, older.Seq)
            .Select(r => new Relationship(newer.Event, r.Kind, older.Event, r.Origin)).ToList();

    internal object ChangeLink(
        BrainReceipt item,
        LinkTurn newer,
        LinkTurn older,
        string previous,
        string kind,
        LinkAssessment? review)
    {
        long a = newer.Seq;
        long b = older.Seq;
        if (writer.Relationship.IsOperatorLink(a, b))
            throw new ApiError(409, "operator_relationship");
        long? receipt = Memory.ReplayLink(item.Text, a, b, previous, kind, review);
        if (receipt != null)
            return new { recorded = kind, revision = receipt, replay = true };
        ExchangeLink current = writer.Relationship.Load(a, b);
        if (!current.Matches(previous, review?.ExpectedRevision))
            throw new ApiError(409, "relationship_conflict");
        if (!current.CanChangeTo(kind))
            throw new ApiError(422, "invalid_relationship");
        writer.Relationship.Save(current, kind, item.Text, item.RunId);
        if (review != null)
            Memory.SaveAssessment(item.Text, a, b, review);
        return new { recorded = kind, revision = Memory.LatestReview(a, b), replay = false };
    }

    List<LinkTurn> IDiscoveryCycleProjection.LinkTurns(BrainReceipt item) =>
        LinkTurns(item);

    List<Relationship> IDiscoveryCycleProjection.PairLinks(LinkTurn newer, LinkTurn older) =>
        PairLinks(newer, older);
}
