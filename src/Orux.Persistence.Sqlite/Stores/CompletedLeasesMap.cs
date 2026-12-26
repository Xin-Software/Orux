namespace Orux.Persistence.Sqlite;

internal sealed class CompletedLeasesMap(SqliteWriteContext db)
{
    internal int UpdateCheckOperatingLease(string run, int runAgeSeconds) =>
        db.Execute(
            """
            WITH lease AS MATERIALIZED (
                SELECT a.root,max(0,unixepoch(r.updated,'subsec')
                    -unixepoch(r.created,'subsec')) AS seconds
                FROM active_admissions a JOIN runs r ON r.id=a.root
                WHERE a.stimulus=(SELECT stimulus FROM active_admissions WHERE root=@run)
            )
            INSERT INTO completed_leases(root) SELECT root FROM lease
            WHERE (SELECT sum(seconds) FROM lease)>=@runAgeSeconds
            """,
            new { run, runAgeSeconds });
}
