using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

[LedgerTable("Checkouts")]
internal sealed partial class SqliteSessionStore
{
    internal static bool HasHolder(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>("SELECT 1 FROM sqlite_master WHERE name='checkouts'")
            != null
        && connection.ExecuteScalar<long?>("SELECT 1 FROM checkouts WHERE holder IS NOT NULL")
            != null;

    public bool HasHolder(string root) =>
        db.Scalar<long?>("SELECT 1 FROM checkouts WHERE holder=@root", new { root }) != null;

    public List<string> InitializeCheckouts() =>
        db.Query<string>("SELECT DISTINCT holder FROM checkouts WHERE holder IS NOT NULL");

    public string? ReadBlockingRun(string owner, string session) =>
        db.Scalar<string>(
            """
            SELECT r.id FROM checkouts c JOIN runs r ON r.id=c.holder
            WHERE c.resource='session/'||@session AND r.session=@session AND r.owner=@owner
            AND r.state='uncertain'
            """,
            new { owner, session });

    private void InsertRequestCheckouts(string resource) =>
        db.Execute(
            "INSERT OR IGNORE INTO checkouts(resource) VALUES(@resource)",
            new { resource });

    private bool UpdateAcquireCheckouts(string root, string request) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=CASE WHEN resource LIKE 'session/%' THEN @root
                END,previous=@root,generation=generation+(previous IS NOT @root)
            WHERE resource=@request AND (holder IS NULL OR holder=@root)
            """,
            new { root, request }) == 1;

    public void ReleaseCheckout(string root) =>
        db.Execute("UPDATE checkouts SET holder=NULL WHERE holder=@root", new { root });

    private void UpdateReleaseChild(string key, string root) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=NULL WHERE resource=@key AND holder=@root
            """,
            new { key, root });

    public void RequestCheckout(string root, string session)
    {
        foreach (string key in Request(session))
        {
            InsertRequestCheckouts(key);
            InsertRequestCheckoutRequests(root, key);
        }
    }

    public bool AcquireCheckout(string root)
    {
        bool held = HasHolder(root);
        List<string> requests = Acquire(root);
        if (requests.Count == 0)
            return false;
        foreach (string key in requests)
            if (!UpdateAcquireCheckouts(root, key))
                throw new InvalidDataException("checkout_conflict");
        UpdateAcquireCheckoutRequests(root);
        return !held;
    }

    public void ReleaseChild(string root, string session)
    {
        string key = "session/" + session;
        UpdateReleaseChild(key, root);
        DeleteReleaseChild(key, root);
    }
}
