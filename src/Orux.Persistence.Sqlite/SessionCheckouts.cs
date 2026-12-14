using Orux.Core;

namespace Orux.Persistence.Sqlite;

// The caller owns the ledger transaction. Only session keys can have holders.
internal sealed class SessionCheckouts(SqliteWriteContext writer)
{
    internal void Request(string root, string session)
    {
        foreach (
            string key in writer.Rows(
                """
                SELECT 'session/'||$0 UNION ALL SELECT 'workspace/'||workspace FROM
                    session_workspaces WHERE session=$0
                UNION ALL SELECT 'environment/'||environment FROM session_environments WHERE
                    session=$0
                """,
                r => r.GetString(0),
                session
            )
        )
        {
            writer.Exec("INSERT OR IGNORE INTO checkouts(resource) VALUES($0)", key);
            writer.Exec(
                "INSERT OR IGNORE INTO checkout_requests(root,resource) VALUES($0,$1)",
                root,
                key
            );
        }
    }

    internal bool Held(string root) =>
        writer.Scalar("SELECT 1 FROM checkouts WHERE holder=$0", root) != null;

    // Refresh contexts only on first acquisition, never on re-entry.
    internal bool Acquire(string root)
    {
        bool held = Held(root);
        List<string> requests = writer.Rows(
            "SELECT resource FROM checkout_requests WHERE root=$0",
            r => r.GetString(0),
            root
        );
        foreach (string request in requests)
        {
            if (
                writer.Exec(
                    """
                    UPDATE checkouts SET holder=CASE WHEN resource LIKE 'session/%' THEN $0
                        END,previous=$0,generation=generation+(previous IS NOT $0)
                    WHERE resource=$1 AND (holder IS NULL OR holder=$0)
                    """,
                    root,
                    request
                ) != 1
            )
                throw new InvalidDataException("checkout_conflict");
        }
        if (requests.Count == 0)
            return false;
        writer.Exec(
            """
            UPDATE checkout_requests AS q SET seen=c.generation, modified=q.modified OR
                (q.seen IS NOT NULL AND q.seen<>c.generation)
            FROM checkouts c WHERE q.root=$0 AND q.resource=c.resource
            """,
            root
        );
        return !held;
    }

    internal void Release(string root) =>
        writer.Exec("UPDATE checkouts SET holder=NULL WHERE holder=$0", root);

    internal void ReleaseChild(string root, string session)
    {
        string key = "session/" + session;
        writer.Exec(
            "UPDATE checkouts SET holder=NULL WHERE resource=$0 AND holder=$1",
            key,
            root
        );
        writer.Exec(
            "DELETE FROM checkout_requests WHERE resource=$0 AND root=$1",
            key,
            root
        );
    }

    internal CheckoutStatus? Status(string root)
    {
        List<(string Key, string? Owner, long Generation, bool Modified)> items = writer.Rows(
            """
            SELECT resource,holder,generation,modified FROM checkout_requests JOIN checkouts
                USING(resource) WHERE root=$0
            """,
            r =>
                (
                    Key: r.GetString(0),
                    Owner: r.IsDBNull(1) ? null : r.GetString(1),
                    Generation: r.GetInt64(2),
                    Modified: r.GetBoolean(3)
                ),
            root
        );
        if (items.Count == 0)
            return null;
        bool waiting =
            items.Any(i => i.Owner != null && i.Owner != root)
            && writer.Scalar(
                "SELECT 1 FROM runs WHERE id=$0 AND state IN ('queued','resuming','cancelling')",
                root
            ) != null;
        return new(
            items.Any(i => i.Owner == root),
            waiting,
            items.Any(i => i.Modified),
            items.ToDictionary(i => i.Key, i => i.Generation)
        );
    }
}
