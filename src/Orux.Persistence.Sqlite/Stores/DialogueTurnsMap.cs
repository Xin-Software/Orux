namespace Orux.Persistence.Sqlite;

[LedgerTable("ConversationCalls")]
[LedgerTable("DialogueTurns")]
internal sealed partial class SqliteConversationStore
{
    public string? ToolActions(long sequence) => db.Scalar<string>(
        """
        SELECT json_group_array(json_remove(c.body,'$.result') ORDER BY c.rowid)
        FROM dialogue_turns d JOIN brain_inbox b USING(event)
        JOIN conversation_calls c ON c.run=b.run
        WHERE d.seq=@sequence HAVING count(*)>0
        """,
        new { sequence });

    public void RecordCall(string run, string visit, int round, int position, string body) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO conversation_calls(run,visit,round,position,body)
            SELECT @run,@visit,@round,@position,@body FROM brain_inbox
            WHERE run=@run AND state='running' AND instr(event,' ')=0
            """,
            new { run, visit, round, position, body });

    public ExperienceProjection? Experience(long sequence) =>
        db.Query<ExperienceProjection>(
            """
            SELECT e.*,(SELECT json_group_array(json_object(
                'id',c.id,'name',c.tool,'status',c.status,
                'availability',c.evidence_availability,
                'result',json(c.result)) ORDER BY c.rowid)
                FROM local_calls c WHERE c.run=e.run) AS Tools
            FROM eligible_exchanges e WHERE e.seq=@sequence
            """,
            new { sequence }).SingleOrDefault();

    public List<long> ExperienceSequences(string thread, long first, long last, int limit) =>
        db.Query<long>(
            """
            SELECT seq FROM eligible_exchanges
            WHERE thread=@thread AND seq BETWEEN @first AND @last ORDER BY seq LIMIT @limit
            """,
            new { thread, first, last, limit });

    public List<ActivateDialogueProjection> ActivateDialogue(
        string thread,
        string? route,
        long seq) =>
        db.Query<ActivateDialogueProjection>(
            """
            SELECT d.seq,substr(b.message,1,384) AS Message
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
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

    public IEnumerable<RecentTurnsProjection> RecentTurns(
        string conversationId,
        string? route,
        long[] covered) =>
        db.Stream<RecentTurnsProjection>(
            """
            SELECT d.seq,d.event,b.message,b.reply
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.thread=@conversationId AND d.route IS @route AND b.state='handled'
            AND b.reply IS NOT NULL AND b.run IS NOT NULL AND instr(d.event,' ')=0
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1)
            AND d.seq NOT IN (SELECT value FROM json_each(@excluded))
            ORDER BY d.seq DESC
            """,
            new
            {
                conversationId,
                route,
                excluded = System.Text.Json.JsonSerializer.Serialize(covered),
            });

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
            INSERT OR IGNORE INTO dialogue_turns(seq,event,thread,route)
            SELECT coalesce((SELECT seq FROM conversation_slots WHERE event=@eventId),
                (SELECT number FROM next_memory_number)),event,@thread,
                CASE WHEN routed THEN focus END FROM focus_pins
            WHERE event=@eventId AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions WHERE
                event=@eventId)
            """,
            new { eventId, thread });

    public List<ExtractBlockProjection> ExtractBlock(
        string thread,
        string? route,
        long start,
        long end) =>
        db.Query<ExtractBlockProjection>(
            """
            SELECT d.event, substr(b.message,1,97) AS Message, substr(b.reply,1,65) AS Reply
                FROM dialogue_turns d
            JOIN brain_inbox b USING(event)
            WHERE d.position BETWEEN @start AND @end
                AND d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            ORDER BY d.position
            """,
            new { thread, route, start, end });
}
