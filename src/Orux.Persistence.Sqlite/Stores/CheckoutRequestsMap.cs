namespace Orux.Persistence.Sqlite;

internal sealed class CheckoutRequestsMap(SqliteWriteContext db)
{
    internal sealed class StatusRow
    {
        internal string? Holder { get; init; }
        internal string Resource { get; init; } = null!;
        internal long Generation { get; init; }
        internal bool Modified { get; init; }
    }

    internal List<string> Acquire(string root) =>
        db.Query<string>("SELECT resource FROM checkout_requests WHERE root=@root", new { root });

    internal List<StatusRow> Status(string root) =>
        db.Query<StatusRow>(
            """
            SELECT resource,holder,generation,modified FROM checkout_requests JOIN checkouts
                USING(resource) WHERE root=@root
            """,
            new { root });

    internal int DeleteReleaseChild(string key, string root) =>
        db.Execute(
            "DELETE FROM checkout_requests WHERE resource=@key AND root=@root",
            new { key, root });

    internal int InsertRequest(string root, string resource) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO checkout_requests(root,resource) VALUES(@root,@resource)
            """,
            new { root, resource });

    internal int UpdateAcquire(string root) =>
        db.Execute(
            """
            UPDATE checkout_requests AS q SET seen=c.generation, modified=q.modified OR
                (q.seen IS NOT NULL AND q.seen<>c.generation)
            FROM checkouts c WHERE q.root=@root AND q.resource=c.resource
            """,
            new { root });
}
