using Orux.Core;

namespace Orux.Persistence.Sqlite;

// The caller owns the ledger transaction. Only session keys can have holders.
internal sealed class SessionCheckouts(SqliteWriteContext writer)
{
    internal void Request(string root, string session)
    {
        foreach (
            string key in writer.Session.SessionWorkspaces.Request(session)
        )
        {
            writer.Session.Checkouts.InsertRequest(key);
            writer.Session.CheckoutRequests.InsertRequest(root, key);
        }
    }

    internal bool Held(string root) =>
        writer.Session.Checkouts.HasHolder(root) != null;

    // Refresh contexts only on first acquisition, never on re-entry.
    internal bool Acquire(string root)
    {
        bool held = Held(root);
        List<string> requests = writer.Session.CheckoutRequests.Acquire(root);
        foreach (string request in requests)
        {
            if (
                writer.Session.Checkouts.UpdateAcquire(root, request) != 1
            )
                throw new InvalidDataException("checkout_conflict");
        }
        if (requests.Count == 0)
            return false;
        writer.Session.CheckoutRequests.UpdateAcquire(root);
        return !held;
    }

    internal void Release(string root) =>
        writer.Session.Checkouts.UpdateRelease(root);

    internal void ReleaseChild(string root, string session)
    {
        string key = "session/" + session;
        writer.Session.Checkouts.UpdateReleaseChild(key, root);
        writer.Session.CheckoutRequests.DeleteReleaseChild(key, root);
    }

    internal CheckoutStatus? Status(string root)
    {
        List<(string Key, string? Owner, long Generation, bool Modified)> items =
            writer.Session.CheckoutRequests.Status(root).Select(r =>
                (
                    Key: r.Resource,
                    Owner: r.Holder,
                    Generation: r.Generation,
                    Modified: r.Modified
)).ToList();
        if (items.Count == 0)
            return null;
        bool waiting =
            items.Any(i => i.Owner != null && i.Owner != root)
            && writer.Execution.Runs.ReadStatus(root) != null;
        return new(
            items.Any(i => i.Owner == root),
            waiting,
            items.Any(i => i.Modified),
            items.ToDictionary(i => i.Key, i => i.Generation));
    }
}
