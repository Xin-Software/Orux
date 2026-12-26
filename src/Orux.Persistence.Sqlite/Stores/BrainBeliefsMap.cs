namespace Orux.Persistence.Sqlite;

internal sealed class BrainBeliefsMap(SqliteWriteContext db)
{
    internal sealed class BeliefsRow
    {
        internal string? Run { get; init; }
        internal string? Belief { get; init; }
        internal string? Opposed { get; init; }
        internal string Id { get; init; } = null!;
        internal string Events { get; init; } = null!;
        internal string State { get; init; } = null!;
    }

    internal sealed class RecallBeliefsRow
    {
        internal string Topic { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal string Event { get; init; } = null!;
    }

    internal List<BeliefsRow> Beliefs(int firstCharacter, string topic, long offset) =>
        db.Query<BeliefsRow>(
            """
            SELECT substr(b.event,@firstCharacter) AS Id,i.run,b.events, json_extract(i.reply,
                '$.belief') AS Belief, json_extract(i.reply,'$.opposed') AS Opposed,
                coalesce(b.decision,CASE
                    WHEN i.state='handled' THEN 'candidate'
                    WHEN i.state IN ('running','queued') THEN 'pending' ELSE i.state END) AS
                State FROM brain_beliefs b JOIN brain_inbox i USING(event)
            WHERE topic=@topic ORDER BY i.seq DESC LIMIT 32 OFFSET @offset
            """,
            new { firstCharacter, topic, offset });

    internal List<string> ExperienceIds(string id) =>
        db.Query<string>(
            """
            SELECT value FROM brain_beliefs b,json_each(b.events) WHERE b.event=@id
            """,
            new { id });

    internal object? ReadRequireNewEvidence(string events, string topic) =>
        db.Scalar(
            """
            SELECT value FROM json_each(@events) EXCEPT
            SELECT value FROM brain_beliefs b,json_each(b.events)
            WHERE topic=@topic AND decision IS NOT NULL
            """,
            new { events, topic });

    internal long? ReadRequireNewEvidenceTopic(string topic) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM brain_beliefs b JOIN brain_inbox i USING(event)
            WHERE topic=@topic AND decision IS NULL AND i.state IN ('queued','running',
                'handled')
            """,
            new { topic });

    internal List<RecallBeliefsRow> RecallBeliefs(string text, int limit) =>
        db.Query<RecallBeliefsRow>(
            """
            SELECT topic,i.run, json_extract(i.reply,'$.belief') AS Reply,b.event
            FROM brain_beliefs b JOIN brain_inbox i USING(event)
            WHERE decision='approved' AND instr(lower(@text),lower(topic))>0
            ORDER BY i.seq DESC LIMIT @limit
            """,
            new { text, limit });

    internal int InsertConsolidate(string eventArg, string topic, string events) =>
        db.Execute(
            """
            INSERT INTO brain_beliefs(event,topic,events) VALUES(@eventArg,@topic,@events)
            """,
            new { eventArg, topic, events });

    internal int UpdateReviewBelief(string decision, string topic, string eventArg) =>
        db.Execute(
            """
            UPDATE brain_beliefs SET decision=@decision
            WHERE topic=@topic AND event=@eventArg AND decision IS NULL AND EXISTS(
                SELECT 1 FROM brain_inbox WHERE event=@eventArg AND state='handled')
            """,
            new { decision, topic, eventArg });

    internal int UpdateReviewBeliefDecision(string topic) =>
        db.Execute(
            """
            UPDATE brain_beliefs SET decision='superseded'
            WHERE topic=@topic AND decision='approved'
            """,
            new { topic });
}
