using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Preserve the six-column receipt format so pinned workflows and rollback still work.
    private void InitializeRelationshipHistory()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='relationship_reviews'") != null)
            return;
        writer.Exec(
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
            """
        );
    }

    private sealed record LinkAssessment(
        long ExpectedRevision,
        int Confidence,
        string Basis,
        string Evidence
    );

    private LinkAssessment Assessment(JsonObject request, List<LinkTurn> turns)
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
        if (request["evidence"] is not JsonArray { Count: > 0 and <= 8 } sources)
            throw new ApiError(422, "invalid_relationship_evidence");
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? id in sources)
            if (id is not JsonValue value || !value.TryGetValue(out string? key)
                || !turns.Exists(t => t.Event == key) || !ids.Add(key!))
                throw new ApiError(422, "invalid_relationship_evidence");
        return new(expected, confidence, basis, JsonSerializer.Serialize(ids));
    }

    private long LatestReview(long newer, long older) => (long)writer.Scalar(
        """
        SELECT coalesce(max(revision),0) FROM relationship_reviews
        WHERE newer=$0 AND older=$1
        """,
        newer,
        older
    )!;

    private void SaveAssessment(string item, long a, long b, LinkAssessment assessment) =>
        writer.Exec(
            """
            UPDATE relationship_reviews SET confidence=$3,basis=$4,evidence=$5
            WHERE item=$0 AND newer=$1 AND older=$2
            """,
            item,
            a,
            b,
            assessment.Confidence,
            assessment.Basis,
            assessment.Evidence
        );

    private sealed record LinkReview(
        string Newer,
        string Older,
        long Revision,
        string Previous,
        string Kind,
        int? Confidence,
        string? Basis,
        string[]? Evidence
    );

    private List<LinkReview> RecentReviews(LinkTurn newer, LinkTurn older, List<LinkTurn> turns)
    {
        List<LinkReview> reviews = writer.Rows(
            """
            SELECT revision,previous,kind,confidence,basis,evidence FROM relationship_reviews
            JOIN relationship_changes USING(item,newer,older)
            WHERE newer=$0 AND older=$1 ORDER BY revision DESC LIMIT 3
            """,
            r => new LinkReview(
                newer.Event,
                older.Event,
                r.GetInt64(0),
                r.GetString(1),
                r.GetString(2),
                r.IsDBNull(3) ? null : r.GetInt32(3),
                Text(r, 4),
                r.IsDBNull(5) ? null : JsonSerializer.Deserialize<string[]>(r.GetString(5))
            ),
            newer.Seq,
            older.Seq
        );
        return reviews.Select(
            review => review.Evidence?.All(id => turns.Exists(t => t.Event == id)) == true
                ? review : review with { Basis = null, Confidence = null, Evidence = null }
        ).ToList();
    }

    private long? ReplayLink(
        string item,
        long newer,
        long older,
        string previous,
        string kind,
        LinkAssessment? review
    )
    {
        var prior = writer.Rows(
            """
            SELECT previous,kind,revision,confidence,basis,evidence FROM relationship_reviews
            JOIN relationship_changes USING(item,newer,older)
            WHERE item=$0 AND newer=$1 AND older=$2
            """,
            r => new
            {
                Previous = r.GetString(0),
                Kind = r.GetString(1),
                Revision = r.GetInt64(2),
                Assessment = r.IsDBNull(3) ? null : new LinkAssessment(
                    r.GetInt64(2) - 1,
                    r.GetInt32(3),
                    r.GetString(4),
                    r.GetString(5)
                ),
            },
            item,
            newer,
            older
        ).SingleOrDefault();
        if (prior == null)
            return null;
        if (prior.Previous != previous || prior.Kind != kind || prior.Assessment != review)
            throw new ApiError(409, "relationship_conflict");
        return prior.Revision;
    }
}
