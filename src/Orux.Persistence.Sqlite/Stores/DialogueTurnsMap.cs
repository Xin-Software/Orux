namespace Orux.Persistence.Sqlite;

[LedgerTable("DialogueTurns")]
internal sealed partial class SqliteConversationStore
{
    private const string EligibleExchanges = """
        FROM dialogue_turns d
        JOIN brain_inbox b USING(event)
        WHERE d.seq BETWEEN @first AND @last AND d.route IS NULL
        AND (@thread IS NULL OR d.thread=@thread) AND instr(d.event,' ')=0
        AND b.state='handled' AND b.run IS NOT NULL AND b.reply IS NOT NULL
        AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
        AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
            m.revision>1)
        """;

    public int CountEarlierExchanges(string thread, long before) =>
        db.Scalar<int>(
            "SELECT count(*) " + EligibleExchanges,
            new { thread, first = 1, last = before - 1 });

    public List<ContextMarker> ContextTimeline(string[] events) =>
        db.Query<ContextMarker>(
            """
            SELECT unixepoch(b.created) AS Received,
                (SELECT focus FROM focus_episodes WHERE event=b.event LIMIT 1) AS Focus,
                t.task AS TaskId, coalesce(json_extract(t.record,'$.state'),'') AS State
            FROM json_each(@ids) j JOIN brain_inbox b ON b.event=j.value
            LEFT JOIN task_updates t ON t.seq=(
                SELECT max(u.seq) FROM task_updates u WHERE u.event=b.event AND u.run=b.run)
            ORDER BY j.key
            """,
            new { ids = System.Text.Json.JsonSerializer.Serialize(events) }).ToList();

    public List<ExperienceProjection> ExperiencePage(
        string? thread,
        long first,
        long last,
        int limit,
        bool compact = false,
        string? terms = null,
        bool earliest = false) =>
        db.Query<ExperienceProjection>(
            $"""
            WITH page AS (
                SELECT d.seq,d.event,d.thread,b.run,b.message,b.reply
                {EligibleExchanges}
                AND (@terms IS NULL OR d.seq IN (
                    SELECT rowid FROM dialogue_search WHERE dialogue_search MATCH @terms
                    AND @earliest=0 ORDER BY rank LIMIT 256)
                    OR (@earliest=1 AND d.seq IN (
                        SELECT rowid FROM dialogue_search WHERE dialogue_search MATCH @terms
                        ORDER BY rowid LIMIT 256)))
                AND (@compact=0 OR d.seq NOT IN (
                    SELECT j.value FROM discovery_items i
                    JOIN json_each(CASE WHEN i.reference GLOB 'window:*'
                        THEN substr(i.reference,8) ELSE '[]' END) j
                    WHERE i.reason='experience' AND i.state='done'
                        AND i.reference GLOB 'window:*'
                    ORDER BY j.value DESC LIMIT -1 OFFSET 24))
                ORDER BY d.seq DESC LIMIT @limit
            )
            SELECT p.*, (SELECT json_group_array(json_object(
                'id',c.id,'name',c.tool,'status',c.status,'availability',c.evidence_availability,
                'result',json(c.result)) ORDER BY c.rowid)
                FROM local_calls c WHERE c.run=p.run) AS Tools
            FROM page p ORDER BY p.seq
            """,
            new { thread, first, last, limit, compact, terms, earliest });

    public List<ActivateDialogueProjection> ActivateDialogue(
        string thread,
        string? route,
        long seq) =>
        db.Query<ActivateDialogueProjection>(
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

    public List<ExchangeProjection> DialogueSeedsSeq(
        string thread,
        string? route,
        string eventArg) =>
        db.Query<ExchangeProjection>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 1 AS Match FROM dialogue_turns d JOIN
                brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.event=@eventArg
            """,
            new { thread, route, eventArg });

    public List<ExchangeProjection> FollowingTurn(
        string thread,
        string? route,
        long after) =>
        db.Query<ExchangeProjection>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 0 AS Match FROM dialogue_turns d JOIN
                brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq>@after ORDER BY d.seq LIMIT 1
            """,
            new { thread, route, after });

    public List<IndexDialogueLinksProjection> IndexDialogueLinks(long after) =>
        db.Query<IndexDialogueLinksProjection>(
            """
            SELECT d.seq,d.thread,d.route,b.message FROM dialogue_turns d
            JOIN brain_inbox b USING(event) WHERE d.seq>@after ORDER BY d.seq LIMIT 128
            """,
            new { after });

    public List<DialogueTurnsLinkTurnsProjection> LinkTurns(
        string thread,
        string? route,
        long seq,
        int limit,
        long? relatedSeq) =>
        db.Query<DialogueTurnsLinkTurnsProjection>(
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

    public List<ExchangeProjection> Neighbours(string thread, string? route, long seq) =>
        db.Query<ExchangeProjection>(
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

    public bool HasDialogueTurn(string thread, string? route, string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.event=@id
            """,
            new { thread, route, id }) != null;

    public bool HasReviewedLink(string origin) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d JOIN exchange_links l ON l.newer=d.seq
            WHERE d.event=@origin AND l.origin='inferred' AND l.active
            """,
            new { origin }) != null;

    public IEnumerable<RecentTurnsProjection> RecentTurns(
        string conversationId,
        string? route,
        int limit) =>
        db.Stream<RecentTurnsProjection>(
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

    public List<RelationshipHistoryProjection> RelationshipHistory(
        string newer,
        string older) =>
        db.Query<RelationshipHistoryProjection>(
            """
            SELECT n.seq, o.seq AS RelatedSeq,n.thread,n.route FROM dialogue_turns n,
                dialogue_turns o
            WHERE n.event=@newer AND o.event=@older AND n.thread=o.thread
                AND n.route IS o.route AND n.seq>o.seq
            """,
            new { newer, older });

    public List<SuggestCorrectionProjection> SuggestCorrection(
        string thread,
        string? route,
        long seq) =>
        db.Query<SuggestCorrectionProjection>(
            """
            SELECT d.seq,b.message FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND d.seq<@seq ORDER BY d.seq DESC LIMIT 32
            """,
            new { thread, route, seq });

    public void RecordDialogue(string eventId, string thread) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO dialogue_turns(event,thread,route)
            SELECT event,@thread,CASE WHEN routed THEN focus END FROM focus_pins
            WHERE event=@eventId AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE
                event=@eventId)
            """,
            new { eventId, thread });

    public List<ExtractBlockProjection> ExtractBlock(
        string thread,
        string? route,
        long start,
        long nextPosition,
        long middle,
        long end) =>
        db.Query<ExtractBlockProjection>(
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

    public long ReadBlocks(string thread, string? route) =>
        db.Scalar<long>(
            """
            SELECT coalesce(max(position),0) FROM dialogue_turns
            WHERE thread=@thread AND route IS @route
            """,
            new { thread, route });

    public bool IsBlockClosed(string origin, int blockSize) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_turns d
            WHERE d.event=@origin AND d.position % @blockSize=0
            """,
            new { origin, blockSize }) != null;
}
