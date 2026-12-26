namespace Orux.Persistence.Sqlite;

internal sealed class DialogueTurnsMap(SqliteWriteContext db)
{
    internal sealed class ActivateDialogueRow
    {
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal bool Linked { get; init; }
    }

    internal sealed class ExchangeRow
    {
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
        internal bool Match { get; init; }
        internal string Kind { get; init; } = null!;
        internal string Origin { get; init; } = null!;
    }

    internal sealed class RecentTurnsRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal sealed class RelationshipHistoryRow
    {
        internal string? Route { get; init; }
        internal long Seq { get; init; }
        internal long RelatedSeq { get; init; }
        internal string Thread { get; init; } = null!;
    }

    internal sealed class LinkTurnsRow
    {
        internal string? Reply { get; init; }
        internal long Seq { get; init; }
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal sealed class SuggestCorrectionRow
    {
        internal long Seq { get; init; }
        internal string Message { get; init; } = null!;
    }

    internal sealed class IndexDialogueLinksRow
    {
        internal string? Route { get; init; }
        internal long Seq { get; init; }
        internal string Thread { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal List<ActivateDialogueRow> ActivateDialogue(
        string thread,
        string? route,
        long seq) =>
        db.Query<ActivateDialogueRow>(
            """
            SELECT d.seq,d.event, substr(b.message,1,384) AS Message, EXISTS(SELECT 1 FROM
                exchange_links l
                       WHERE l.active AND (l.newer=d.seq OR l.older=d.seq)) AS Linked FROM
                dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq<@seq ORDER BY d.seq DESC LIMIT 64
            """,
            new { thread, route, seq });

    internal List<ExchangeRow> DialogueSeedsSeq(
        string thread,
        string? route,
        string eventArg) =>
        db.Query<ExchangeRow>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 1 AS Match FROM dialogue_turns d JOIN
                brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.event=@eventArg
            """,
            new { thread, route, eventArg });

    internal List<ExchangeRow> FollowingTurn(
        string thread,
        string? route,
        long after) =>
        db.Query<ExchangeRow>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 0 AS Match FROM dialogue_turns d JOIN
                brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq>@after ORDER BY d.seq LIMIT 1
            """,
            new { thread, route, after });

    internal List<IndexDialogueLinksRow> IndexDialogueLinks(long after) =>
        db.Query<IndexDialogueLinksRow>(
            """
            SELECT d.seq,d.thread,d.route,b.message FROM dialogue_turns d
            JOIN brain_inbox b USING(event) WHERE d.seq>@after ORDER BY d.seq LIMIT 128
            """,
            new { after });

    internal List<LinkTurnsRow> LinkTurns(
        string thread,
        string? route,
        long seq,
        int limit,
        long? relatedSeq) =>
        db.Query<LinkTurnsRow>(
            """
            WITH recent AS (
                SELECT d.seq FROM dialogue_turns d JOIN brain_inbox b USING(event)
                WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq<=@seq ORDER BY d.seq DESC LIMIT @limit
            ), linked AS (
                SELECT d.seq FROM exchange_links l JOIN dialogue_turns d ON d.seq=l.older
                JOIN brain_inbox b USING(event)
                WHERE l.newer=@seq AND l.active AND d.thread=@thread AND d.route IS @route AND
                b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
                ORDER BY l.older DESC LIMIT @limit
            )
            SELECT d.seq,d.event, substr(b.message,1,384) AS Message, substr(b.reply,1,256) AS
                Reply FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE (d.seq=@relatedSeq OR d.seq IN (SELECT seq FROM recent UNION SELECT seq FROM
                linked))
                AND d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            ORDER BY d.seq=@seq DESC,d.seq IN (SELECT seq FROM linked) DESC,d.seq=@relatedSeq DESC,
                d.seq DESC
            LIMIT @limit
            """,
            new { thread, route, seq, limit, relatedSeq });

    internal List<ExchangeRow> Neighbours(string thread, string? route, long seq) =>
        db.Query<ExchangeRow>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 0 AS Match,l.kind,l.origin
            FROM exchange_links l JOIN dialogue_turns d
                ON d.seq=CASE WHEN l.newer=@seq THEN l.older ELSE l.newer END
            JOIN brain_inbox b USING(event)
            WHERE (l.newer=@seq OR l.older=@seq) AND l.active AND d.thread=@thread AND d.route
                IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            ORDER BY l.kind='supersedes' DESC,l.origin='operator' DESC,d.seq DESC LIMIT 8
            """,
            new { thread, route, seq });

    internal long? ReadRelationshipHistory(string thread, string? route, string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.event=@id
            """,
            new { thread, route, id });

    internal long? ReadReviewRelationship(string origin) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d JOIN exchange_links l ON l.newer=d.seq
            WHERE d.event=@origin AND l.origin='inferred' AND l.active
            """,
            new { origin });

    internal IEnumerable<RecentTurnsRow> RecentTurns(
        string conversationId,
        string? route,
        int limit) =>
        db.Stream<RecentTurnsRow>(
            """
            WITH recent AS (
                SELECT * FROM dialogue_turns WHERE thread=@conversationId AND route IS @route
                ORDER BY seq DESC LIMIT @limit
            )
            SELECT d.event,b.message,b.reply FROM recent d
            JOIN brain_inbox b USING(event)
            WHERE d.thread=@conversationId AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) ORDER BY d.seq DESC
            """,
            new { conversationId, route, limit });

    internal List<RelationshipHistoryRow> RelationshipHistory(
        string newer,
        string older) =>
        db.Query<RelationshipHistoryRow>(
            """
            SELECT n.seq, o.seq AS RelatedSeq,n.thread,n.route FROM dialogue_turns n,
                dialogue_turns o
            WHERE n.event=@newer AND o.event=@older AND n.thread=o.thread
                AND n.route IS o.route AND n.seq>o.seq
            """,
            new { newer, older });

    internal List<SuggestCorrectionRow> SuggestCorrection(
        string thread,
        string? route,
        long seq) =>
        db.Query<SuggestCorrectionRow>(
            """
            SELECT d.seq,b.message FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq<@seq ORDER BY d.seq DESC LIMIT 32
            """,
            new { thread, route, seq });

    internal int InsertRecordDialogue(string eventId, string thread) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO dialogue_turns(event,thread,route)
            SELECT event,@thread,CASE WHEN routed THEN focus END FROM focus_pins
            WHERE event=@eventId AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE
                event=@eventId)
            """,
            new { eventId, thread });

    internal sealed class ExtractBlockRow
    {
        internal string Event { get; init; } = null!;
        internal string Message { get; init; } = null!;
        internal string Reply { get; init; } = null!;
    }

    internal List<ExtractBlockRow> ExtractBlock(
        string thread,
        string? route,
        long start,
        long nextPosition,
        long middle,
        long end) =>
        db.Query<ExtractBlockRow>(
            """
            SELECT d.event, substr(b.message,1,97) AS Message, substr(b.reply,1,65) AS Reply
                FROM dialogue_turns d
            JOIN brain_inbox b USING(event)
            WHERE d.position IN (@start,@nextPosition,
                @middle,@end)
                AND d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            ORDER BY d.position
            """,
            new { thread, route, start, nextPosition, middle, end });

    internal object? ReadBlocks(string thread, string? route) =>
        db.Scalar(
            """
            SELECT coalesce(max(position),0) FROM dialogue_turns
            WHERE thread=@thread AND route IS @route
            """,
            new { thread, route });

    internal long? ReadClosedBlock(string origin, int blockSize) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d
            WHERE d.event=@origin AND d.position % @blockSize=0
            """,
            new { origin, blockSize });
}
