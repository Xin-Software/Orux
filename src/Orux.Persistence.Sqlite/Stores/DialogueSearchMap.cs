namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDialogueSearchMap(SqliteWriteContext db) : DialogueSearchMap
{
    internal override List<DialogueTurnsMap.ExchangeRow> DialogueSeeds(
        string thread,
        string? route,
        string phrase,
        int limit) =>
        db.Query<DialogueTurnsMap.ExchangeRow>(
            """
            SELECT d.seq,d.event,b.run,b.message,b.reply, 1 AS Match FROM dialogue_search JOIN
                dialogue_turns d ON d.seq=dialogue_search.rowid
            JOIN brain_inbox b ON b.event=d.event
            WHERE d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND
                m.revision>1) AND dialogue_search MATCH @phrase
            ORDER BY bm25(dialogue_search,2.0,1.0),d.seq DESC LIMIT @limit
            """,
            new { thread, route, phrase, limit });
}
