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

    public long? HasHolder(string root) =>
        db.Scalar<long?>("SELECT 1 FROM checkouts WHERE holder=@root", new { root });

    public List<string> InitializeCheckouts() =>
        db.Query<string>("SELECT DISTINCT holder FROM checkouts WHERE holder IS NOT NULL");

    public object? ReadBlockingRun(string owner, string session) =>
        db.Scalar(
            """
            SELECT r.id FROM checkouts c JOIN runs r ON r.id=c.holder
            WHERE c.resource='session/'||@session AND r.session=@session AND r.owner=@owner
            AND r.state='uncertain'
            """,
            new { owner, session });

    public int InsertRequestCheckouts(string resource) =>
        db.Execute(
            "INSERT OR IGNORE INTO checkouts(resource) VALUES(@resource)",
            new { resource });

    public int UpdateAcquireCheckouts(string root, string request) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=CASE WHEN resource LIKE 'session/%' THEN @root
                END,previous=@root,generation=generation+(previous IS NOT @root)
            WHERE resource=@request AND (holder IS NULL OR holder=@root)
            """,
            new { root, request });

    public int UpdateRelease(string root) =>
        db.Execute("UPDATE checkouts SET holder=NULL WHERE holder=@root", new { root });

    public int UpdateReleaseChild(string key, string root) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=NULL WHERE resource=@key AND holder=@root
            """,
            new { key, root });
}
