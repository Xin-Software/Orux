namespace Orux.Persistence.Sqlite;

[LedgerTable("CheckoutRequests")]
internal sealed partial class SqliteSessionStore
{
    private List<string> Acquire(string root) =>
        db.Query<string>("SELECT resource FROM checkout_requests WHERE root=@root", new { root });

    public CheckoutStatus? Status(string root)
    {
        List<StatusRow> rows = db.Query<StatusRow>(
            """
            SELECT resource,holder,generation,modified FROM checkout_requests JOIN checkouts
                USING(resource) WHERE root=@root
            """,
            new { root });
        if (rows.Count == 0)
            return null;
        bool waiting = rows.Any(r => r.Holder != null && r.Holder != root)
            && db.Scalar(
                """
                SELECT 1 FROM runs WHERE id=@root AND state IN ('queued','resuming','cancelling')
                """,
                new { root }) != null;
        return new(
            rows.Any(r => r.Holder == root),
            waiting,
            rows.Any(r => r.Modified),
            rows.ToDictionary(r => r.Resource, r => r.Generation));
    }

    private sealed class StatusRow
    {
        public string? Holder { get; init; }
        public string Resource { get; init; } = null!;
        public long Generation { get; init; }
        public bool Modified { get; init; }
    }

    private void DeleteReleaseChild(string key, string root) =>
        db.Execute(
            "DELETE FROM checkout_requests WHERE resource=@key AND root=@root",
            new { key, root });

    private void InsertRequestCheckoutRequests(string root, string resource) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO checkout_requests(root,resource) VALUES(@root,@resource)
            """,
            new { root, resource });

    private void UpdateAcquireCheckoutRequests(string root) =>
        db.Execute(
            """
            UPDATE checkout_requests AS q SET seen=c.generation, modified=q.modified OR
                (q.seen IS NOT NULL AND q.seen<>c.generation)
            FROM checkouts c WHERE q.root=@root AND q.resource=c.resource
            """,
            new { root });
}
