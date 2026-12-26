namespace Orux.Persistence.Sqlite;

internal sealed class DiscoveryMembersMap(SqliteWriteContext db)
{
    internal sealed class DiscoveryViewRow
    {
        internal string? Reply { get; init; }
        internal string Event { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string Message { get; init; } = null!;
    }

    internal List<DiscoveryViewRow> DiscoveryView(
        string sourceId,
        string origin) =>
        db.Query<DiscoveryViewRow>(
            """
            SELECT b.event,b.run, substr(message,1,256) AS Message, substr(reply,1,256) AS
                Reply FROM discovery_members m JOIN brain_inbox b USING(event)
            WHERE m.item=@sourceId AND m.event!=@origin ORDER BY m.rowid LIMIT 3
            """,
            new { sourceId, origin });

    internal long? HasEvent(string origin) =>
        db.Scalar<long?>("SELECT 1 FROM discovery_members WHERE event=@origin", new { origin });

    internal long? ReadDiscoveryMember(string item, string eventId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM discovery_members WHERE item=@item AND event=@eventId",
            new { item, eventId });

    internal int InsertQueueEpisode(string eventArg, string item) =>
        db.Execute(
            "INSERT INTO discovery_members(event, item) VALUES(@eventArg,@item)",
            new { eventArg, item });
}
