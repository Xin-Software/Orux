using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string LearningPrefix = " consolidate ";

    private static bool IsLearning(string id) =>
        id.StartsWith(LearningPrefix, StringComparison.Ordinal);

    private void InitializeLearning() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS brain_beliefs(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),topic TEXT NOT NULL,
            events TEXT NOT NULL,decision TEXT
        );
        CREATE INDEX IF NOT EXISTS belief_topic ON brain_beliefs(topic);
        UPDATE brain_beliefs SET topic=lower(topic) WHERE topic!=lower(topic);
        UPDATE brain_beliefs SET decision='superseded'
        WHERE decision='approved' AND rowid NOT IN (
            SELECT max(rowid) FROM brain_beliefs WHERE decision='approved' GROUP BY topic
        );
        """
    );

    private static string[] EvidenceIds(JsonElement data, string key)
    {
        if (!data.TryGetProperty(key, out JsonElement items)
            || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 8)
            throw new ApiError(422, "invalid_evidence");
        string[] ids = items.EnumerateArray().Select(
            item => Fields.Key(item.ValueKind == JsonValueKind.String ? item.GetString() : null)
        ).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw new ApiError(422, "invalid_evidence");
        return ids;
    }

    internal object Consolidate(string topic, JsonElement data)
    {
        Catalog.Secrets.Reject(topic);
        string[] ids = EvidenceIds(data, "events");
        if (ids.Length < 2)
            throw new ApiError(422, "invalid_evidence");
        string events = JsonSerializer.Serialize(ids);
        return writer.Write(
            () =>
            {
                if (!RequireBrain().Enabled)
                    throw new ApiError(409, "brain_disabled");
                if (writer.Scalar(
                    """
                    SELECT count(*) FROM focus_episodes WHERE event IN
                        (SELECT value FROM json_each($0))
                    """,
                    events
                ) is not long count || count != ids.Length)
                    throw new ApiError(422, "invalid_evidence");
                RequireNewEvidence(topic, events);
                string id = LearningPrefix + Guid.NewGuid().ToString("N");
                writer.Exec(
                    """
                    INSERT INTO brain_inbox(event,thread,message,remember,created)
                    VALUES($0,$0,$1,0,$2)
                    """,
                    id,
                    topic,
                    Now()
                );
                writer.Exec(
                    "INSERT INTO brain_beliefs(event,topic,events) VALUES($0,$1,$2)",
                    id,
                    topic,
                    events
                );
                writer.AfterCommit(Wake);
                return Beliefs(topic, 0)[0];
            }
        );
    }

    private void RequireNewEvidence(string topic, string events)
    {
        if (writer.Scalar(
            """
            SELECT 1 FROM brain_beliefs b JOIN brain_inbox i USING(event)
            WHERE topic=$0 AND decision IS NULL AND i.state IN ('queued','running','handled')
            """,
            topic
        ) != null)
            throw new ApiError(409, "belief_pending");
        if (writer.Scalar(
            """
            SELECT value FROM json_each($0) EXCEPT
            SELECT value FROM brain_beliefs b,json_each(b.events)
            WHERE topic=$1 AND decision IS NOT NULL
            """,
            events,
            topic
        ) == null)
            throw new ApiError(409, "no_new_evidence");
    }

    internal object ReviewBelief(string topic, string id, string decision) => writer.Write(
        () =>
        {
            if (decision is not ("approve" or "reject"))
                throw new ApiError(422, "invalid_decision");
            if (decision == "approve")
                writer.Exec(
                    """
                    UPDATE brain_beliefs SET decision='superseded'
                    WHERE topic=$0 AND decision='approved'
                    """,
                    topic
                );
            if (writer.Exec(
                """
                UPDATE brain_beliefs SET decision=$0
                WHERE topic=$1 AND event=$2 AND decision IS NULL AND EXISTS(
                    SELECT 1 FROM brain_inbox WHERE event=$2 AND state='handled')
                """,
                decision == "approve" ? "approved" : "rejected",
                topic,
                LearningPrefix + id
            ) != 1)
                throw new ApiError(409, "belief_changed");
            return Beliefs(topic, 0)[0];
        }
    );

    private sealed record Belief(string Topic, string Run, string Text, string Id);

    private Belief[] RecallBeliefs(string text, int limit) =>
        limit <= 0 ? [] : writer.Rows(
            """
            SELECT topic,i.run,json_extract(i.reply,'$.belief'),b.event
            FROM brain_beliefs b JOIN brain_inbox i USING(event)
            WHERE decision='approved' AND instr(lower($0),lower(topic))>0
            ORDER BY i.seq DESC LIMIT $1
            """,
            row => new Belief(
                row.GetString(0),
                row.GetString(1),
                row.GetString(2),
                row.GetString(3)[LearningPrefix.Length..]
            ),
            text,
            limit
        ).ToArray();

    private object[] Experiences(string id) => !IsLearning(id) ? [] : writer.Rows<object>(
        """
        SELECT e.event,e.focus,i.run,i.created,
            CASE WHEN length(i.message)<=1024 THEN i.message
                ELSE substr(i.message,1,512)||'…'||substr(i.message,-512) END
            ||' → '||
            CASE WHEN length(i.reply)<=1024 THEN i.reply
                ELSE substr(i.reply,1,512)||'…'||substr(i.reply,-512) END,
            json_extract(p.proposal,'$.prediction'),p.evaluation,
            substr(p.observation,1,256),json_extract(p.proposal,'$.confidence'),
            json_extract(p.proposal,'$.desiredOutcome')
        FROM focus_episodes e JOIN brain_inbox i USING(event)
        LEFT JOIN brain_promises p ON p.id=e.event AND EXISTS(
            SELECT 1 FROM brain_origins WHERE run=p.source AND event=e.event)
        WHERE e.event IN (SELECT value FROM brain_beliefs b,json_each(b.events)
            WHERE b.event=$0) ORDER BY e.seq
        """,
        row => new
        {
            @event = row.GetString(0),
            context = row.GetString(1),
            run = row.GetString(2),
            time = row.GetString(3),
            excerpt = row.GetString(4),
            prediction = Text(row, 5),
            evaluation = Text(row, 6),
            observation = Text(row, 7),
            confidence = row.IsDBNull(8) ? (long?)null : row.GetInt64(8),
            desiredOutcome = Text(row, 9),
            expectations = RelatedPredictions(row.GetString(0)),
        },
        id
    ).ToArray();

    // Keep each episode distinct even when it gave rise to several predictions.
    private object RelatedPredictions(string eventId) => writer.Rows(
        """
        SELECT id,json_extract(proposal,'$.prediction'),json_extract(proposal,'$.confidence'),
            evaluation,substr(observation,1,256),json_extract(proposal,'$.desiredOutcome')
        FROM brain_promises p JOIN brain_origins o ON o.run=p.source
        WHERE o.event=$0 AND p.id!=$0 AND json_extract(proposal,'$.prediction') IS NOT NULL
        ORDER BY p.rowid LIMIT 16
        """,
        row => new
        {
            id = row.GetString(0),
            prediction = row.GetString(1),
            confidence = row.GetInt64(2),
            evaluation = Text(row, 3),
            observation = Text(row, 4),
            desiredOutcome = Text(row, 5),
        },
        eventId
    );

    internal string CheckCandidate(string id, string reply)
    {
        JsonElement result;
        try
        {
            result = JsonSerializer.Deserialize<JsonElement>(reply);
        }
        catch (JsonException)
        {
            throw new ApiError(422, "invalid_belief");
        }
        Fields.Object(result, "belief", "opposed");
        string? belief = Fields.Text(result, "belief", 512);
        if (string.IsNullOrWhiteSpace(belief) || belief.Contains('\0'))
            throw new ApiError(422, "invalid_belief");
        Catalog.Secrets.Reject(belief);
        string[] opposed = EvidenceIds(result, "opposed");
        lock (writer.Sync)
            if (opposed.Except(ExperienceIds(id)).Any())
                throw new ApiError(422, "invalid_evidence");
        return JsonSerializer.Serialize(new { belief, opposed });
    }

    private bool SaveCandidate(string id, string reply)
    {
        return writer.Write(
            () =>
            {
                writer.Exec(
                    "UPDATE brain_inbox SET state='handled',reply=$1 WHERE event=$0",
                    id,
                    CheckCandidate(id, reply)
                );
                return true;
            }
        );
    }

    private IEnumerable<string> ExperienceIds(string id) => writer.Rows(
        "SELECT value FROM brain_beliefs b,json_each(b.events) WHERE b.event=$0",
        r => r.GetString(0),
        id
    );

    internal object[] Beliefs(string topic, long offset)
    {
        lock (writer.Sync)
            return writer.Rows<object>(
                """
                SELECT substr(b.event,$0),i.run,b.events,json_extract(i.reply,'$.belief'),
                    json_extract(i.reply,'$.opposed'),coalesce(b.decision,CASE
                        WHEN i.state='handled' THEN 'candidate'
                        WHEN i.state IN ('running','queued') THEN 'pending' ELSE i.state END)
                FROM brain_beliefs b JOIN brain_inbox i USING(event)
                WHERE topic=$1 ORDER BY i.seq DESC LIMIT 32 OFFSET $2
                """,
                row => new
                {
                    id = row.GetString(0),
                    run = Text(row, 1),
                    events = JsonSerializer.Deserialize<string[]>(row.GetString(2)),
                    belief = Text(row, 3),
                    opposed = JsonSerializer.Deserialize<string[]>(Text(row, 4) ?? "[]"),
                    state = row.GetString(5),
                },
                LearningPrefix.Length + 1,
                topic,
                offset
            ).ToArray();
    }
}
