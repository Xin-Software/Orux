namespace Orux.Persistence.Sqlite;

internal sealed class DialoguePositionsMap(SqliteWriteContext db)
{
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
                FROM dialogue_positions p JOIN dialogue_turns d USING(seq)
            JOIN brain_inbox b USING(event)
            WHERE p.thread=@thread AND p.route IS @route AND p.position IN (@start,@nextPosition,
                @middle,@end)
                AND d.thread=@thread AND d.route IS @route AND b.state='handled'
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1)
            ORDER BY p.position
            """,
            new { thread, route, start, nextPosition, middle, end });

    internal object? ReadBlocks(string thread, string? route) =>
        db.Scalar(
            """
            SELECT coalesce(max(position),0) FROM dialogue_positions
            WHERE thread=@thread AND route IS @route
            """,
            new { thread, route });

    internal long? ReadClosedBlock(string origin, int blockSize) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM dialogue_positions p JOIN dialogue_turns d USING(seq)
            WHERE d.event=@origin AND p.position % @blockSize=0
            """,
            new { origin, blockSize });
}
