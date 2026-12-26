using Dapper;
using Microsoft.Data.Sqlite;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteCheckoutsMap(SqliteWriteContext db) : CheckoutsMap
{
    internal static bool HasHolder(SqliteConnection connection) =>
        connection.ExecuteScalar<long?>("SELECT 1 FROM sqlite_master WHERE name='checkouts'")
            != null
        && connection.ExecuteScalar<long?>("SELECT 1 FROM checkouts WHERE holder IS NOT NULL")
            != null;

    internal override long? HasHolder(string root) =>
        db.Scalar<long?>("SELECT 1 FROM checkouts WHERE holder=@root", new { root });

    internal override List<string> InitializeCheckouts() =>
        db.Query<string>("SELECT DISTINCT holder FROM checkouts WHERE holder IS NOT NULL");

    internal override object? ReadBlockingRun(string owner, string session) =>
        db.Scalar(
            """
            SELECT r.id FROM checkouts c JOIN runs r ON r.id=c.holder
            WHERE c.resource='session/'||@session AND r.session=@session AND r.owner=@owner
            AND r.state='uncertain'
            """,
            new { owner, session });

    internal override int InsertRequest(string resource) =>
        db.Execute(
            "INSERT OR IGNORE INTO checkouts(resource) VALUES(@resource)",
            new { resource });

    internal override int UpdateAcquire(string root, string request) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=CASE WHEN resource LIKE 'session/%' THEN @root
                END,previous=@root,generation=generation+(previous IS NOT @root)
            WHERE resource=@request AND (holder IS NULL OR holder=@root)
            """,
            new { root, request });

    internal override int UpdateRelease(string root) =>
        db.Execute("UPDATE checkouts SET holder=NULL WHERE holder=@root", new { root });

    internal override int UpdateReleaseChild(string key, string root) =>
        db.Execute(
            """
            UPDATE checkouts SET holder=NULL WHERE resource=@key AND holder=@root
            """,
            new { key, root });
}
