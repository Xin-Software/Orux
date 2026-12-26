namespace Orux.Persistence.Sqlite;

internal sealed class DispatchingMap(SqliteWriteContext db)
{
    internal int DeleteRelease(string run) =>
        db.Execute("DELETE FROM dispatching WHERE run=@run", new { run });

    internal int InsertClaim(string run) =>
        db.Execute("INSERT INTO dispatching(run) VALUES(@run)", new { run });
}
