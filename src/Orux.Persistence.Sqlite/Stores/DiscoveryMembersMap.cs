namespace Orux.Persistence.Sqlite;

[LedgerTable("DiscoveryMembers")]
internal sealed partial class SqliteDiscoveryStore
{
    public List<DiscoveryMembersDiscoveryViewProjection> DiscoveryViewDiscoveryMembers(
        string sourceId,
        string origin) =>
        db.Query<DiscoveryMembersDiscoveryViewProjection>(
            """
            SELECT b.event,b.run, substr(message,1,256) AS Message, substr(reply,1,256) AS
                Reply FROM discovery_members m JOIN brain_inbox b USING(event)
            WHERE m.item=@sourceId AND m.event!=@origin ORDER BY m.rowid LIMIT 3
            """,
            new { sourceId, origin });

    public bool HasEvent(string origin) =>
        db.Scalar<long?>(
            "SELECT 1 FROM discovery_members WHERE event=@origin",
            new { origin }) != null;

    public bool IsMember(string item, string eventId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM discovery_members WHERE item=@item AND event=@eventId",
            new { item, eventId }) != null;

    public void QueueEpisode(string eventArg, string item) =>
        db.Execute(
            "INSERT INTO discovery_members(event, item) VALUES(@eventArg,@item)",
            new { eventArg, item });
}
