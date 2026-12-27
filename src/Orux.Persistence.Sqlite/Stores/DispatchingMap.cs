namespace Orux.Persistence.Sqlite;

internal sealed class SqliteDispatchingMap(SqliteWriteContext db) : DispatchingMap
{
    public override int DeleteRelease(string run) =>
        db.Execute("DELETE FROM dispatching WHERE run=@run", new { run });

    public override int InsertClaim(string run) =>
        db.Execute("INSERT INTO dispatching(run) VALUES(@run)", new { run });
}
