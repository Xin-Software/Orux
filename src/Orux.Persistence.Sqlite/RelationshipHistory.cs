using static Orux.Persistence.Sqlite.MemoryRecallIndex;
using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class MemoryRecallIndex
{
    // Preserve the six-column receipt format so pinned workflows and rollback still work.
    private void InitializeRelationshipHistory()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='relationship_reviews'") != null)
            return;
        writer.Execute(
            """
            CREATE TABLE relationship_reviews(
                item TEXT,newer INTEGER,older INTEGER,revision INTEGER,
                confidence INTEGER CHECK(confidence BETWEEN 0 AND 100),
                basis TEXT,evidence TEXT,created INTEGER,
                PRIMARY KEY(newer,older,revision),UNIQUE(item,newer,older),
                FOREIGN KEY(item,newer,older) REFERENCES relationship_changes(item,newer,older)
                    ON DELETE CASCADE);
            INSERT INTO relationship_reviews(item,newer,older,revision)
                SELECT item,newer,older,
                    row_number() OVER(PARTITION BY newer,older ORDER BY rowid)
                FROM relationship_changes;
            CREATE TRIGGER record_relationship AFTER INSERT ON relationship_changes BEGIN
                INSERT INTO relationship_reviews(item,newer,older,revision,created)
                SELECT NEW.item,NEW.newer,NEW.older,coalesce(max(revision),0)+1,unixepoch()
                FROM relationship_reviews WHERE newer=NEW.newer AND older=NEW.older;
            END;
            """);
    }

    internal sealed record LinkAssessment(
        long ExpectedRevision,
        int Confidence,
        string Basis,
        string Evidence);

    internal LinkAssessment Assessment(JsonObject request, List<LinkTurn> turns)
    {
        if (request["expectedRevision"] is not JsonValue version
            || !version.TryGetValue(out long expected) || expected < 0)
            throw new ApiError(422, "invalid_relationship_revision");
        if (request["confidence"] is not JsonValue score
            || !score.TryGetValue(out int confidence) || confidence is < 0 or > 100)
            throw new ApiError(422, "invalid_relationship_confidence");
        string basis = (string?)request["basis"] ?? "";
        if (string.IsNullOrWhiteSpace(basis) || basis.Length > 256)
            throw new ApiError(422, "invalid_relationship_basis");
        Catalog.Secrets.Reject(basis);
        return new(expected, confidence, basis, LinkSources(request, turns));
    }

    private static string LinkSources(JsonObject request, List<LinkTurn> turns)
    {
        if (request["evidence"] is not JsonArray { Count: > 0 and <= 8 } sources)
            throw new ApiError(422, "invalid_relationship_evidence");
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? id in sources)
            if (id is not JsonValue value || !value.TryGetValue(out string? key)
                || !turns.Exists(t => t.Event == key) || !ids.Add(key!))
                throw new ApiError(422, "invalid_relationship_evidence");
        return JsonSerializer.Serialize(ids);
    }

    internal long LatestReview(long newer, long older) =>
        (long)writer.Relationship.RelationshipReviews.ReadLatestReview(newer, older)!;

    internal void SaveAssessment(string item, long a, long b, LinkAssessment assessment) =>
        writer.Relationship.RelationshipReviews.UpdateSaveAssessment(
            item,
            a,
            b,
            assessment.Confidence,
            assessment.Basis,
            assessment.Evidence);

    internal sealed record LinkReview(
        string Newer,
        string Older,
        long Revision,
        string Previous,
        string Kind,
        int? Confidence,
        string? Basis,
        string[]? Evidence);

    internal List<LinkReview> RecentReviews(LinkTurn newer, LinkTurn older, List<LinkTurn> turns) =>
        ReadReviews(newer, older, id => turns.Exists(t => t.Event == id), long.MaxValue, 3);

    internal List<LinkReview> ReadReviews(
        LinkTurn newer,
        LinkTurn older,
        Func<string, bool> visible,
        long before,
        int limit)
    {
        List<LinkReview> reviews = writer.Relationship.RelationshipReviews.ReadReviews(
                                newer.Seq,
                                older.Seq,
                                before,
                                limit).Select(r => new LinkReview(
                                    newer.Event,
                                    older.Event,
                                    r.Revision,
                                    r.Previous,
                                    r.Kind,
                                    r.Confidence,
                                    r.Basis,
r.Evidence is null ? null : JsonSerializer.Deserialize<string[]>(r.Evidence!))).ToList();
        return reviews.Select(
            review => review.Evidence?.All(visible) == true
                ? review : review with
                {
                    Basis = null,
                    Confidence = null,
                    Evidence =
                     null
                }).ToList();
    }

    internal long? ReplayLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        LinkAssessment? review)
    {
        var prior =
            writer.Relationship.RelationshipReviews.ReplayLink(item, newer, older).Select(r => new
            {
                Previous = r.Previous,
                Kind = r.Kind,
                Revision = r.Revision,
                Assessment = r.Confidence is null ? null : new LinkAssessment(
                    r.Revision - 1,
                    r.Confidence.Value,
                    r.Basis,
                    r.Evidence),
            }).SingleOrDefault();
        if (prior == null)
            return null;
        if (prior.Previous != previous || prior.Kind != kind || prior.Assessment != review)
            throw new ApiError(409, "relationship_conflict");
        return prior.Revision;
    }
}

internal sealed record RelationshipHistoryQuery(
    string Newer,
    string Older,
    long Before)
    : IQuery<object>;

internal sealed class RelationshipHistoryHandler(
    SqliteWriteContext writer,
    MemoryRecallIndex ledger)
    : QueryHandler<RelationshipHistoryQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(RelationshipHistoryQuery message)
    {
        string newer = message.Newer;
        string older = message.Older;
        lock (writer.Sync)
        {
            var pair =
                writer.Conversation.DialogueTurns.RelationshipHistory(newer, older).Select(r => new
                {
                    A = new LinkTurn(r.Seq, newer, "", null),
                    B = new LinkTurn(r.RelatedSeq, older, "", null),
                    Thread = r.Thread,
                    Route = r.Route,
                }).SingleOrDefault();
            if (pair == null)
                return Array.Empty<LinkReview>();
            bool Visible(string id) => writer.Conversation.DialogueTurns.ReadRelationshipHistory(
                                pair.Thread,
                                pair.Route,
                                id) != null;
            if (!Visible(newer) || !Visible(older))
                return Array.Empty<LinkReview>();
            return ledger.ReadReviews(pair.A, pair.B, Visible, message.Before, 16);
        }
    }
}
