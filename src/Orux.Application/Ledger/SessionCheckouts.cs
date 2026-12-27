namespace Orux.Application.Ledger;

// The caller owns the ledger transaction. Only session keys can have holders.
internal sealed class SessionCheckouts(LedgerSession writer)
{
    internal void Request(string root, string session)
    {
        foreach (
            string key in writer.Session.Request(session)
        )
        {
            writer.Session.InsertRequestCheckouts(key);
            writer.Session.InsertRequestCheckoutRequests(root, key);
        }
    }

    internal bool Held(string root) =>
        writer.Session.HasHolder(root) != null;

    // Refresh contexts only on first acquisition, never on re-entry.
    internal bool Acquire(string root)
    {
        bool held = Held(root);
        List<string> requests = writer.Session.Acquire(root);
        foreach (string request in requests)
        {
            if (
                writer.Session.UpdateAcquireCheckouts(root, request) != 1
            )
                throw new InvalidDataException("checkout_conflict");
        }
        if (requests.Count == 0)
            return false;
        writer.Session.UpdateAcquireCheckoutRequests(root);
        return !held;
    }

    internal void Release(string root) =>
        writer.Session.UpdateRelease(root);

    internal void ReleaseChild(string root, string session)
    {
        string key = "session/" + session;
        writer.Session.UpdateReleaseChild(key, root);
        writer.Session.DeleteReleaseChild(key, root);
    }

    internal CheckoutStatus? Status(string root) => writer.Session.Status(root);
}
