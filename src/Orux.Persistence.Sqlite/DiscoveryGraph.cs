using static Orux.Persistence.Sqlite.DiscoveryCycle;
using Orux.Application;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ConversationAttention;
using static Orux.Persistence.Sqlite.MemoryRecallIndex;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCycle
{
    private bool ReviewRelationship(string origin) =>
        writer.Conversation.DialogueTurns.ReadReviewRelationship(origin)
            != null && DiscoveryRevision()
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
        var scope = writer.Discovery.DiscoveryItems.LinkTurns(item.RunId).Select(r => new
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
        List<LinkTurn> turns = writer.Conversation.DialogueTurns.LinkTurns(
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
        writer.Relationship.ExchangeLinks.PairLinks(newer.Seq, older.Seq)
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
        if (writer.Relationship.ExchangeLinks.ReadChangeLink(a, b) != null)
            throw new ApiError(409, "operator_relationship");
        long? receipt = Memory.ReplayLink(item.Text, a, b, previous, kind, review);
        if (receipt != null)
            return new { recorded = kind, revision = receipt, replay = true };
        if (review != null && review.ExpectedRevision != Memory.LatestReview(a, b))
            throw new ApiError(409, "relationship_conflict");
        string current = PairLinks(newer, older).SingleOrDefault()?.Kind ?? "none";
        if (current != previous)
            throw new ApiError(409, "relationship_conflict");
        if (kind == "none" && current == "none")
            throw new ApiError(422, "invalid_relationship");
        writer.Relationship.ExchangeLinks.UpdateChangeLink(a, b);
        if (kind != "none")
            writer.Relationship.ExchangeLinks.InsertChangeLink(a, b, kind);
        writer.Relationship.RelationshipChanges.InsertChangeLink(
            item.Text,
            a,
            b,
            previous,
            kind,
            item.RunId);
        if (review != null)
            Memory.SaveAssessment(item.Text, a, b, review);
        return new { recorded = kind, revision = Memory.LatestReview(a, b), replay = false };
    }
}

internal sealed record LinkViewQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class LinkViewHandler(
    SqliteWriteContext writer,
    MemoryRecallIndex Memory,
    SqliteConversation Conversation,
    DiscoveryCycle ledger)
    : QueryHandler<LinkViewQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(LinkViewQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            List<LinkTurn> turns = ledger.LinkTurns(item);
            if (turns.Count < 2)
                return null;
            var edges = new List<Relationship>();
            var history = new List<LinkReview>();
            foreach (LinkTurn newer in turns)
                foreach (LinkTurn older in turns.Where(t => t.Seq < newer.Seq))
                {
                    edges.AddRange(ledger.PairLinks(newer, older));
                    history.AddRange(Memory.RecentReviews(newer, older, turns));
                }
            IEnumerable<LinkTurn> ordered = turns.OrderBy(t => t.Seq);
            object? block = Conversation.DiscoveryBlock(item);
            return new { turns = ordered, edges, history, block };
        }
    }
}

internal sealed record RelateCommand(
    BrainReceipt Item,
    JsonObject Request,
    bool Assessed)
    : ICommand<object>;

internal sealed class RelateHandler(
    MemoryRecallIndex Memory,
    DiscoveryCycle ledger)
    : CommandHandler<RelateCommand, object>
{
    /// <inheritdoc />
    protected override object Execute(RelateCommand message)
    {
        JsonObject request = message.Request;
        List<LinkTurn> turns = ledger.LinkTurns(message.Item);
        LinkTurn? newer = turns.Find(t => t.Event == (string?)request["newer"]);
        LinkTurn? older = turns.Find(t => t.Event == (string?)request["older"]);
        if (newer == null || older == null || newer.Seq <= older.Seq)
            throw new ApiError(422, "invalid_relationship");
        string kind = (string?)request["kind"] ?? "";
        string previous = (string?)request["previous"] ?? "";
        if (kind != "none" && !RelationshipKind(kind))
            throw new ApiError(422, "invalid_relationship");
        LinkAssessment? review = message.Assessed ? Memory.Assessment(request, turns) : null;
        return ledger.ChangeLink(message.Item, newer, older, previous, kind, review);
    }
}
