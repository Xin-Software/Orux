namespace Orux.Persistence.Sqlite;

internal sealed class SqliteCheckoutRequestsMap(SqliteWriteContext db) : CheckoutRequestsMap
{

    internal override List<string> Acquire(string root) =>
        db.Query<string>("SELECT resource FROM checkout_requests WHERE root=@root", new { root });

    internal override List<StatusRow> Status(string root) =>
        db.Query<StatusRow>(
            """
            SELECT resource,holder,generation,modified FROM checkout_requests JOIN checkouts
                USING(resource) WHERE root=@root
            """,
            new { root });

    internal override int DeleteReleaseChild(string key, string root) =>
        db.Execute(
            "DELETE FROM checkout_requests WHERE resource=@key AND root=@root",
            new { key, root });

    internal override int InsertRequest(string root, string resource) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO checkout_requests(root,resource) VALUES(@root,@resource)
            """,
            new { root, resource });

    internal override int UpdateAcquire(string root) =>
        db.Execute(
            """
            UPDATE checkout_requests AS q SET seen=c.generation, modified=q.modified OR
                (q.seen IS NOT NULL AND q.seen<>c.generation)
            FROM checkouts c WHERE q.root=@root AND q.resource=c.resource
            """,
            new { root });
}
