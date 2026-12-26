namespace Orux.Persistence.Sqlite;

internal sealed class SqliteOperatingAdmissionsMap(SqliteWriteContext db) : OperatingAdmissionsMap
{
    internal override long? HasRoot(string root) =>
        db.Scalar<long?>("SELECT 1 FROM operating_admissions WHERE root=@root", new { root });

    internal override long? ReadAdmitted(string stimulus) =>
        db.Scalar<long?>(
            "SELECT 1 FROM active_admissions WHERE stimulus=@stimulus LIMIT 1",
            new { stimulus });

    internal override int InsertAdmitOperating(string root, string stimulus, long period) =>
        db.Execute(
            """
            INSERT INTO operating_admissions(root, stimulus, period) VALUES(@root,@stimulus,
                @period)
            """,
            new { root, stimulus, period });

    internal override int UpdateCheckOperatingLease(string run, int runAgeSeconds) =>
        db.Execute(
            """
            WITH lease AS MATERIALIZED (
                SELECT a.root,max(0,unixepoch(r.updated,'subsec')
                    -unixepoch(r.created,'subsec')) AS seconds
                FROM active_admissions a JOIN runs r ON r.id=a.root
                WHERE a.stimulus=(SELECT stimulus FROM active_admissions WHERE root=@run)
            )
            UPDATE operating_admissions SET completed=1 WHERE root IN (SELECT root FROM lease)
            AND (SELECT sum(seconds) FROM lease)>=@runAgeSeconds
            """,
            new { run, runAgeSeconds });
}
