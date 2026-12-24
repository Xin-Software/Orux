using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private bool ReviewRelationship(string origin) =>
        writer.Scalar(
            """
            SELECT 1 FROM dialogue_turns d JOIN exchange_links l ON l.newer=d.seq
            WHERE d.event=$0 AND l.origin='inferred' AND l.active
            """,
            origin
        ) != null && DiscoveryRevision() is { } revision
            && Catalog.DesignFor(revision.Version)?.Rows.Any(
                row => row.Kind == "Agent records"
                    && row.Configuration?.TryGetValue("method", out JsonElement method) == true
                    && method.GetString() == "discoveryGraph"
            ) == true;

    private sealed record LinkTurn(long Seq, string Event, string Message, string? Reply);

    // A background run can inspect only this slice of the originating operator route.
    private List<LinkTurn> LinkTurns(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        int limit = Math.Min(8, RequireBrain().Settings.HistoryLimit);
        var scope = writer.Rows(
            """
            SELECT t.thread,t.route,t.seq,substr(b.message,1,384) FROM discovery_items i
            JOIN dialogue_turns t ON t.event=i.origin JOIN brain_inbox b ON b.event=t.event
            WHERE i.run=$0 AND i.state='running'
                AND i.reason IN ('experience','interest')
            """,
            r => new
            {
                Thread = r.GetString(0),
                Route = Text(r, 1),
                Seq = r.GetInt64(2),
                Message = r.GetString(3),
            },
            item.RunId
        ).SingleOrDefault();
        if (scope == null || limit < 2)
            return [];
        DialogueMatch? related = ActivateDialogue(
            scope.Thread,
            scope.Route,
            scope.Message,
            scope.Seq,
            limit - 1
        );
        List<LinkTurn> turns = writer.Rows(
            $"""
            WITH recent AS (
                SELECT d.seq FROM dialogue_turns d JOIN brain_inbox b USING(event)
                WHERE {EligibleDialogue} AND d.seq<=$2 ORDER BY d.seq DESC LIMIT $3
            ), linked AS (
                SELECT d.seq FROM exchange_links l JOIN dialogue_turns d ON d.seq=l.older
                JOIN brain_inbox b USING(event)
                WHERE l.newer=$2 AND l.active AND {EligibleDialogue}
                ORDER BY l.older DESC LIMIT $3
            )
            SELECT d.seq,d.event,substr(b.message,1,384),substr(b.reply,1,256)
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE (d.seq=$4 OR d.seq IN (SELECT seq FROM recent UNION SELECT seq FROM linked))
                AND {EligibleDialogue}
            ORDER BY d.seq=$2 DESC,d.seq IN (SELECT seq FROM linked) DESC,d.seq=$4 DESC,d.seq DESC
            LIMIT $3
            """,
            r => new LinkTurn(r.GetInt64(0), r.GetString(1), r.GetString(2), Text(r, 3)),
            scope.Thread,
            scope.Route,
            scope.Seq,
            limit,
            related?.Seq
        );
        return turns.FirstOrDefault()?.Seq == scope.Seq ? turns : [];
    }

    internal object? LinkView(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            List<LinkTurn> turns = LinkTurns(item);
            if (turns.Count < 2)
                return null;
            var edges = new List<Relationship>();
            var history = new List<LinkReview>();
            foreach (LinkTurn newer in turns)
                foreach (LinkTurn older in turns.Where(t => t.Seq < newer.Seq))
                {
                    edges.AddRange(PairLinks(newer, older));
                    history.AddRange(RecentReviews(newer, older, turns));
                }
            IEnumerable<LinkTurn> ordered = turns.OrderBy(t => t.Seq);
            object? block = Conversation.DiscoveryBlock(item);
            return new { turns = ordered, edges, history, block };
        }
    }

    private List<Relationship> PairLinks(LinkTurn newer, LinkTurn older) => writer.Rows(
        """
        SELECT kind,origin FROM exchange_links WHERE newer=$0 AND older=$1 AND active
        """,
        r => new Relationship(newer.Event, r.GetString(0), older.Event, r.GetString(1)),
        newer.Seq,
        older.Seq
    );

    internal object Relate(
        BrainReceipt item,
        JsonObject request,
        bool assessed = false
    ) => writer.Write<object>(
        () =>
        {
            List<LinkTurn> turns = LinkTurns(item);
            LinkTurn? newer = turns.Find(t => t.Event == (string?)request["newer"]);
            LinkTurn? older = turns.Find(t => t.Event == (string?)request["older"]);
            if (newer == null || older == null || newer.Seq <= older.Seq)
                throw new ApiError(422, "invalid_relationship");
            string kind = (string?)request["kind"] ?? "";
            string previous = (string?)request["previous"] ?? "";
            if (kind != "none" && !RelationshipKind(kind))
                throw new ApiError(422, "invalid_relationship");
            LinkAssessment? review = assessed ? Assessment(request, turns) : null;
            return ChangeLink(item, newer, older, previous, kind, review);
        }
    );

    private object ChangeLink(
        BrainReceipt item,
        LinkTurn newer,
        LinkTurn older,
        string previous,
        string kind,
        LinkAssessment? review
    )
    {
        long a = newer.Seq;
        long b = older.Seq;
        if (writer.Scalar(
            "SELECT 1 FROM exchange_links WHERE newer=$0 AND older=$1 AND origin='operator'",
            a,
            b
        ) != null)
            throw new ApiError(409, "operator_relationship");
        long? receipt = ReplayLink(item.Text, a, b, previous, kind, review);
        if (receipt != null)
            return new { recorded = kind, revision = receipt, replay = true };
        if (review != null && review.ExpectedRevision != LatestReview(a, b))
            throw new ApiError(409, "relationship_conflict");
        string current = PairLinks(newer, older).SingleOrDefault()?.Kind ?? "none";
        if (current != previous)
            throw new ApiError(409, "relationship_conflict");
        if (kind == "none" && current == "none")
            throw new ApiError(422, "invalid_relationship");
        writer.Exec("UPDATE exchange_links SET active=0 WHERE newer=$0 AND older=$1", a, b);
        if (kind != "none")
            writer.Exec(
                "INSERT OR REPLACE INTO exchange_links VALUES($0,$1,$2,'discovery',1)",
                a,
                b,
                kind
            );
        writer.Exec(
            "INSERT INTO relationship_changes VALUES($0,$1,$2,$3,$4,$5)",
            item.Text,
            a,
            b,
            previous,
            kind,
            item.RunId
        );
        if (review != null)
            SaveAssessment(item.Text, a, b, review);
        return new { recorded = kind, revision = LatestReview(a, b), replay = false };
    }
}
